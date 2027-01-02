// [职责] 设置页：工具条/通用/书写/墨迹/AI/数据与隐私。
// [测试] --settingsaudit

using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using InkEngine;
using InkLocalization;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace InkUi;

/// <summary>
/// 完整界面：收起态是**一个球**，点开是一条**按钮带**；球就是带子最左那一格。
///
/// 这是第一版，刻意只做"按钮 ＋ 命中测试"（色带、粗细滑块、「更多」抽屉都还没有）：
/// 先把**坐标 / DPI / 脏区 / 输入拦截**这四件最容易出错的事验对，
/// 后面搬色带和抽屉都只是堆代码（见 计划-底层对接界面.md 阶段 2）。
///
/// 它只认引擎的三个接口：画自己、解释点击、改状态走命令。
/// </summary>

public sealed partial class FullUi
{
    // ---- 上带右端的"动作"按钮（照假面板）------------------------------------
    //
    // 假面板里：**清空**原来挂在橡皮那条的右端（按住 0.8 秒防误触）；
    // 2026-11-15 用户定：橡皮带不再放清空，清屏统一走主条垃圾桶（单击 + 可撤销）。
    // **全选**仍挂在选择那条的右端，点一下就执行。
    //
    // **关闭白板**（2026-09-27 用户定的）挂白板那条的右端，点一下就执行。
    // 它是"白板格点第一下不再关板"补上的那一半：关板从此**只有这一个手动入口**
    //（另一条是"开穿透会自动关板"的互斥，那是自动的、不是入口）。
    //
    // 位置：上带**最右端**。2026-11-15 起橡皮带不再挂「清空」，
    // 清屏统一走主条垃圾桶；这里的动作只剩选择三连、截图粘贴。
    private enum BandAction { None = 0, SelectAll, Copy, Paste, PasteImage }

    /// <summary>
    /// 「选择」上带右端的三连（2026-11-03 用户定）：全选 / 复制 / 粘贴。
    /// 触摸屏没有快捷键，复制粘贴必须有一个不用键盘的入口；
    /// 放这里而不是选中操作条，是因为"先选中、再操作"的顺序就是这个带子。
    ///
    /// **极简档只留复制 / 粘贴**：5 格时带子只有两百来像素，三个动作会把
    /// 「矩形 / 套索」挤到 5px（实测算式），那一档全选仍可双击选择格。
    /// </summary>
    private static readonly BandAction[] SelectBandActions =
        { BandAction.SelectAll, BandAction.Copy, BandAction.Paste };

    private static readonly BandAction[] SelectBandActionsNarrow =
        { BandAction.Copy, BandAction.Paste };

    private BandAction[] SelectActionsNow =>
        Density <= BandDensity.Minimal ? SelectBandActionsNarrow : SelectBandActions;

    private BandAction ActionOf(int bandCell) => bandCell switch
    {
        8 => BandAction.SelectAll,    // 单动作口径的兜底；实际按 ActionAt 取三连
        // 2026-11-03：**截图格是 9、图形格是 10**（文本插到 7 之后整体后移了一格）。
        // 以前这里写的是 10，结果「粘贴图片」挂到了图形那条上，截图条反而没有按钮。
        9 => BandAction.PasteImage,   // 截图那条：把剪贴板里的东西粘进来（8.3.0 从分段里拆出来）
        _ => BandAction.None,
    };

    /// <summary>这一条带上动作按钮有几个（选择那条是三个，其余最多一个）。</summary>
    private int ActionCount => _bandCell == 8
        ? SelectActionsNow.Length
        : ActionOf(_bandCell) == BandAction.None ? 0 : 1;

    private BandAction ActionAt(int i)
    {
        if (_bandCell == 8)
        {
            var actions = SelectActionsNow;
            return i >= 0 && i < actions.Length ? actions[i] : BandAction.None;
        }
        return i == 0 ? ActionOf(_bandCell) : BandAction.None;
    }
    private BandAction CurAction => ActionOf(_bandCell);

    private const float ActionW = 92f;

    /// <summary>窄动作按钮的宽（62 = 图标 16 + 两字 + 留白；选择三连是纯文字）。</summary>
    private const float ActionWTight = 62f;

    private float ActionWidthOf(BandAction a) => a switch
    {
        // 全选 / 复制 / 粘贴：两字 + 留白
        BandAction.SelectAll or BandAction.Copy or BandAction.Paste => ActionWTight,
        _ => ActionW,
    };

    /// <summary>三个动作按钮之间的缝（选择那条带才有三个）。</summary>
    private const float ActionGap = 6f;

    private float ActionWidthAt(int i) =>
        _bandCell == 8 ? ActionWTight
        : ActionWidthOf(ActionAt(i));

    /// <summary>动作区整块：贴在带子最右端，三个按钮从左到右排。</summary>
    private RectF ActionGroupRect()
    {
        var band = BandRect();
        float right = band.MaxX - BarInset();
        float cy = (band.MinY + band.MaxY) * 0.5f;
        float w = 0f;
        for (int i = 0; i < ActionCount; i++)
            w += ActionWidthAt(i) + (i > 0 ? ActionGap : 0f);
        return new RectF
        {
            MinX = right - w, MinY = cy - Tokens.SegmentHeight * 0.5f,
            MaxX = right, MaxY = cy + Tokens.SegmentHeight * 0.5f,
        };
    }

    private RectF ActionRectAt(int i)
    {
        var g = ActionGroupRect();
        float x = g.MinX;
        for (int k = 0; k < i; k++) x += ActionWidthAt(k) + ActionGap;
        return new RectF
        {
            MinX = x, MinY = g.MinY,
            MaxX = x + ActionWidthAt(i), MaxY = g.MaxY,
        };
    }

    /// <summary>单动作那条带用的旧口径（等于第 0 个）。</summary>
    private RectF ActionRect() => ActionRectAt(0);

    /// <summary>指针落在第几个动作按钮上（-1 = 不在）。</summary>
    private int ActionHitAt(float x, float y)
    {
        for (int i = 0; i < ActionCount; i++)
            if (ActionRectAt(i).Contains(x, y)) return i;
        return -1;
    }

    /// <summary>动作按钮要占的横向空间（色片 / 分段 / 滑条都得让位）。</summary>
    private float ActionReserve
    {
        get
        {
            if (ActionCount == 0) return 0f;
            float w = 0f;
            for (int i = 0; i < ActionCount; i++)
                w += ActionWidthAt(i) + (i > 0 ? ActionGap : 0f);
            return w + 10f;
        }
    }

    /// <summary>"刚按完闪一下"的时刻（动作按钮的点击反馈）。</summary>
    private double _actionFlashUntil = double.NegativeInfinity;
    /// <summary>
    /// 垃圾桶自己的闪烁时刻。**不能和 `_actionFlashUntil` 共用**：
    /// 双击「选择」格（= 全选）也会设 `_actionFlashUntil`，共用会让垃圾桶跟着闪
    /// （2026-12-11 用户实测："双击选中的时候垃圾桶清屏图标会闪一下"）。
    /// </summary>
    private double _trashFlashUntil = double.NegativeInfinity;

    /// <summary>
    /// **双击选择格 = 全选**（用户 2026-09-27 定）。照的是 InkClass 那个"经典交互"：
    /// 它那边是 500ms 内双击选择图标 = 全选（`MW_FloatBar.cs` 的 500ms 双击检测）。
    ///
    /// ⚠ **双击能跟"单击换档"共存，全靠"只有两档"**：连点两下正好转两格、回到原档，
    ///   所以双击的净效果就是"全选，模式没动"（见 `Activate` 里 case 7 那一支）。
    ///   哪天选择方式加到**三档**，这条就不成立了（连点两下会净退一格）——
    ///   那时候要么去掉双击全选，要么加判定延迟（那时单击换档会迟钝，不划算）。
    /// </summary>
    private const double SelectDoubleClickMs = 500;
    private double _lastSelCellClickMs = double.NegativeInfinity;
    /// <summary>
    /// 双击的**第一下之前**那一档选择方式。
    /// 第二下用它把档位抵回去（第一下若已经切过档，这里正好抵掉）——
    /// 这样"从别的工具双击进来"和"已经在选择工具上双击"两种情况的结果一致：
    /// **全选 + 模式回到双击前**。
    /// </summary>
    private SelectMode _selModeBeforeDoubleClick = SelectMode.Rect;

    /// <summary>
    /// 动作按钮被点：按语义分派。选择那条的三连（全选 / 复制 / 粘贴）走同一条路。
    /// </summary>
    private void HandleBandAction(int i)
    {
        if (_host == null) return;
        switch (ActionAt(i))
        {
            case BandAction.PasteImage:
                // 粘贴图片：点一下就执行——就是批注内的 Ctrl+V。
                _host.Commands.Paste();
                break;
            case BandAction.Copy:
                _host.Commands.Copy();
                break;
            case BandAction.Paste:
                _host.Commands.Paste();
                break;
            default:
                _host.Commands.SelectAll();
                break;
        }
        _actionFlashUntil = _host.NowMs + 260;
    }

    /// <summary>
    /// 动作按钮：图标 ＋ 文字；点击后闪一下。
    ///
    /// 2026-11-03：「选择」那条右端变成**三连**（全选 / 复制 / 粘贴），纯文字、无图标——
    /// 三个都是两个字，加图标会挤成小方块；其余带子仍是一个图标 + 文字。
    /// 2026-12-10：白板的「关闭白板 ✕」随旧白板带一起删除，退出白板走 ☰ 菜单。
    /// </summary>
    private void DrawBandAction(ID2D1DeviceContext ctx)
    {
        if (!RailOpen) return;
        int n = ActionCount;
        for (int i = 0; i < n; i++)
            DrawOneBandAction(ctx, ActionAt(i), ActionRectAt(i), textOnly: _bandCell == 8);
    }

    private void DrawOneBandAction(ID2D1DeviceContext ctx, BandAction a, in RectF r, bool textOnly)
    {
        if (a == BandAction.None) return;
        bool paste = a == BandAction.PasteImage;
        var ink = InkCol;
        var rr = new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 7f, 7f);
        var tint = Tokens.Accent;

        ctx.FillRoundedRectangle(rr, Brush(ctx, new Color4(tint.R, tint.G, tint.B, 0.08f)));
        ctx.DrawRoundedRectangle(rr, Brush(ctx, BorderCol), 1f);

        // 三连（全选 / 复制 / 粘贴）：纯文字居中，不画图标
        if (textOnly)
        {
            string text = a switch
            {
                BandAction.SelectAll => "全选",
                BandAction.Copy => "复制",
                BandAction.Paste => "粘贴",
                _ => "",
            };
            _widgets.Text(ctx, text, r, 12.5f, Brush(ctx, InkCol));
            if (_host != null && _host.NowMs < _actionFlashUntil)
                ctx.DrawRoundedRectangle(rr, Brush(ctx, Tokens.Accent), 2f);
            return;
        }

        var iconBox = new RectF { MinX = r.MinX + 6f, MinY = r.MinY, MaxX = r.MinX + 28f, MaxY = r.MaxY };
        IconAtlas.DrawCentered(ctx, paste ? "image" : "selectAll",
                                iconBox, 16f, Brush(ctx, ink));
        var labelBox = new RectF { MinX = r.MinX + 28f, MinY = r.MinY, MaxX = r.MaxX - 6f, MaxY = r.MaxY };
        bool tight = Density <= BandDensity.Compact;
        _widgets.Text(ctx, paste ? (tight ? "粘贴" : "粘贴图片")
                              : "全选",
                      labelBox, 12.5f, Brush(ctx, InkCol));

        if (_host != null && _host.NowMs < _actionFlashUntil)
            ctx.DrawRoundedRectangle(rr, Brush(ctx, Tokens.Accent), 2f);
    }

    // ---- 粗细预览：数字 ＋ **真实大小** --------------------------------------
    //
    // 用户 2026-09-17 的三句话：
    //   ①"笔和激光笔调节大小的时候可不可以显示笔号"（要一个读数）；
    //   ②"调节大小的时候那个点和实际大小是不是应该一样大，但是太大了装不下，
    //      我又不希望改动界面怎么办"；
    //   ③"面积橡皮擦的大小调整的时候也能预览实际大小"。
    //
    // 矛盾在于：滑条右端那个预览点最多只能占带子高（34 像素），而笔能到 40、
    // 整笔橡皮的圈能到 96、面积橡皮的块高能到 259 —— 装不下。
    //
    // 解法：**预览画到带子外面去**（带子在上就往上画，在下就往下画），
    // 并且把它算进 `QueryBounds()`——引擎是按那份矩形裁剪界面画的，
    // 不这么做画出去的部分会被裁掉。面板尺寸、布局一个像素都不用改，
    // 而且它只在"拖滑条 / 指针停在滑条上"时出现，平时那份矩形一点都不变。

    // **橡皮不给预览**（2026-10-09 晚用户："橡皮擦滑动的时候会显示'几百乘几百'的预览，
    // 那个是不是也不需要"）——橡皮的块头由落点自己说话，滑条上不再弹尺寸气泡；
    // 笔 / 荧光笔 / 激光 / 白板（板色片）照旧。
    private bool SizePreviewVisible =>
        BandOpen() && BandHasSlider && !BandHasTextSize
        && (_host == null
            || _host.State.Tool is not (Tool.Eraser or Tool.PixelEraser))
        && (_sliderDragging || _hover == 300);

    /// <summary>真实落点的宽高（逻辑像素）。**和引擎里那套落点同源**（都读 st.Width）。</summary>
    private (float W, float H) TrueSize(in UiState st)
    {
        return st.Tool switch
        {
            Tool.Eraser => (st.Width * 2f, st.Width * 2f),      // 引擎给的是半径 → 画出来是直径
            Tool.PixelEraser => (st.Width, st.Width * 1.618f),  // 黄金比例矩形（和落点一模一样）
            _ => (st.Width, st.Width),                          // 笔 / 荧光笔 / 激光 = 线宽
        };
    }

    private RectF SizePreviewRect(in UiState st)
    {
        var (w, h) = TrueSize(st);
        var band = BandRect();
        var (left, right) = SliderTrackRange();
        float kx = left + (right - left) * SliderT(st);
        float bw = MathF.Max(w, 58f) + 20f;      // 形状 + 左右留白
        float bh = h + 36f;                      // 上：形状；下：数字
        float top = BandAbove() ? band.MinY - 8f - bh : band.MaxY + 8f;
        // 横向夹在屏幕里：滑钮在最左/最右时，气泡会被推到屏幕外看不见
        float x0 = kx - bw * 0.5f, x1 = kx + bw * 0.5f;
        float lo = _screen.MinX + 4f, hi = _screen.MaxX - 4f;
        if (x0 < lo) { x1 += lo - x0; x0 = lo; }
        if (x1 > hi) { x0 -= x1 - hi; x1 = hi; }
        return new RectF
        {
            MinX = x0, MinY = top,
            MaxX = x1, MaxY = top + bh,
        };
    }

    /// <summary>读数。全是**逻辑像素**，和引擎里那个值同源（面积橡皮报"宽×高"）。</summary>
    private string SizeLabel(in UiState st)
    {
        return st.Tool switch
        {
            Tool.PixelEraser => $"{st.Width:F0}×{st.Width * 1.618f:F0}",
            Tool.Eraser => $"{st.Width * 2f:F0}",
            _ => $"{st.Width:F0}",
        };
    }

    private void DrawSizePreview(ID2D1DeviceContext ctx, in UiState st)
    {
        if (!SizePreviewVisible) return;

        var box = SizePreviewRect(st);
        var (w, h) = TrueSize(st);
        var bg = new RoundedRectangle(new Vortice.RawRectF(box.MinX, box.MinY, box.MaxX, box.MaxY), 10f, 10f);
        ctx.FillRoundedRectangle(bg, Brush(ctx, _dark ? Tokens.PanelDark : Tokens.PanelLight));
        ctx.DrawRoundedRectangle(bg, Brush(ctx, BorderCol), 1f);

        float cx = (box.MinX + box.MaxX) * 0.5f;
        float cy = box.MinY + 6f + h * 0.5f;
        DrawTrueSizeShape(ctx, st, new Vector2(cx, cy), w, h);

        var textBox = new RectF
        {
            MinX = box.MinX + 4f, MinY = box.MinY + 6f + h,
            MaxX = box.MaxX - 4f, MaxY = box.MaxY - 3f,
        };
        _widgets.Text(ctx, SizeLabel(st), textBox, 12f, Brush(ctx, InkCol));
    }

    /// <summary>按真实尺寸画一个"这一笔/这一块有多大"的样子。配色和落点光标一致。</summary>
    private void DrawTrueSizeShape(ID2D1DeviceContext ctx, in UiState st, Vector2 c, float w, float h)
    {
        var white = new Color4(1f, 1f, 1f, 0.85f);
        var dark = new Color4(0.22f, 0.28f, 0.38f, 0.9f);

        switch (st.Tool)
        {
            case Tool.Eraser:                       // 和整笔橡皮的落点圆环同一套
                ctx.FillEllipse(new Ellipse(c, w * 0.5f, w * 0.5f),
                                Brush(ctx, new Color4(0.35f, 0.55f, 0.95f, 0.10f)));
                ctx.DrawEllipse(new Ellipse(c, w * 0.5f + 0.9f, w * 0.5f + 0.9f), Brush(ctx, white), 1.8f);
                ctx.DrawEllipse(new Ellipse(c, w * 0.5f, w * 0.5f), Brush(ctx, dark), 1.8f);
                break;

            case Tool.PixelEraser:                  // 和面积橡皮的落点矩形同一套
            {
                var r = new Vortice.RawRectF(c.X - w * 0.5f, c.Y - h * 0.5f, c.X + w * 0.5f, c.Y + h * 0.5f);
                ctx.FillRectangle(r, Brush(ctx, new Color4(0.35f, 0.55f, 0.95f, 0.22f)));
                ctx.DrawRectangle(r, Brush(ctx, dark), 1.8f);
                break;
            }

            case Tool.Laser:                        // 和激光落点同一个红点
                ctx.FillEllipse(new Ellipse(c, w * 0.5f + 1f, w * 0.5f + 1f), Brush(ctx, white));
                ctx.FillEllipse(new Ellipse(c, w * 0.5f, w * 0.5f),
                                Brush(ctx, new Color4(1f, 0.16f, 0.16f, 0.95f)));
                break;

            case Tool.Highlighter:
            {
                // **圆盘**，和屏幕上的落点一模一样（`Overlay.DrawHighlighterDisc`：
                // 半径 = 半个笔宽，填充用荧光笔本色，外面套白／深两层描边）。
                //
                // 我第一版在这儿画了"一根那么粗的短条"，理由是"荧光笔画出来就是一大条"——
                // 那是**想当然**：点一下的落点就是个圆盘，短条反而和真实落点对不上，
                // 用户一眼就看出来了（"荧光笔的预览怎么不是圆的"）。
                // 规矩只有一条：**预览 = 那个工具在屏幕上的落点**。
                float r = w * 0.5f;
                ctx.FillEllipse(new Ellipse(c, r, r),
                                Brush(ctx, new Color4(st.HighlighterColor.R, st.HighlighterColor.G,
                                                      st.HighlighterColor.B, 0.22f)));
                ctx.DrawEllipse(new Ellipse(c, r + 0.75f, r + 0.75f), Brush(ctx, white), 1.5f);
                ctx.DrawEllipse(new Ellipse(c, r - 0.75f, r - 0.75f),
                                Brush(ctx, new Color4(0.22f, 0.28f, 0.38f, 0.55f)), 1.5f);
                break;
            }

            default:                                // 笔：一个实心圆 = 这一笔有多粗（用**当前笔色**）
                ctx.FillEllipse(new Ellipse(c, w * 0.5f, w * 0.5f), Brush(ctx, st.Color));
                break;
        }
    }

    private int HitSwatch(float x, float y)
    {
        if (!BandHasSwatches) return -1;
        if (!RailOpen) return -1;      // 还是一条色线时不吃点击（指针一靠近它就会张开）
        for (int i = 0; i < SwatchCount; i++)
            if (SwatchRect(i).Contains(x, y)) return i;
        return -1;
    }

    private int HitSegment(float x, float y)
    {
        int n = BandSegmentCount;
        if (!RailOpen) return -1;
        for (int i = 0; i < n; i++)
            if (SegmentRect(i, n).Contains(x, y)) return i;
        return -1;
    }

    /// <summary>
    /// 色带的**强制状态**（先于一切悬停规则）：取色板 / 字号菜单打开时必须张开；
    /// 用属性卡片的格（阶段 1 = 笔）时必须保持收起那条 10px 色线——属性在卡片里
    /// （2026-12-09）。返回 true = 状态已定，<see cref="UpdateRail"/> 直接返回。
    /// </summary>
    private bool ApplyRailForcedState()
    {
        if (UsesCard(_bandCell))
        {
            // 它顺手把"当前是什么色"留在了屏幕上（色线就是当前笔色），和球里那道色环呼应。
            // **排在取色板之前**：笔的取色板现在从卡片里长出来（贴在卡片上方），
            // 不再需要把旧色带撑开——撑开会把卡片挤到一边、还露出已经搬走的旧控件。
            _railHover = false;
            _railEnterAtMs = _railExitAtMs = double.NegativeInfinity;
            if (_rail.Value >= 0.001f) _rail.To(0f, Tokens.RailMs);
            return true;
        }
        if (_penPickerOpen || _textFontMenuOpen)
        {
            _railHover = true;
            _railEnterAtMs = _railExitAtMs = double.NegativeInfinity;
            _rail.To(1f, Tokens.RailMs);
            return true;
        }
        return false;
    }

    /// <summary>色线 / 设置条该不该张开。判据：指针碰到它、或者正在拖滑条。</summary>
    private void UpdateRail()
    {
        if (!BandVisible())
        {
            _penPickerOpen = false;
            _penPickDragging = false;
            CloseTextFontMenu();
            HideCardsForChrome();         // 面板整个藏起来（贴边/隐藏模式）时临时卡收、锁定卡暂藏
            _rail.To(0f, 0);
            _railHover = false;
            return;
        }
        if (ApplyRailForcedState()) return;

        // ---- 写字与色带的边界（2026-10-09 二轮定稿，用户原话：
        //      "只要收起来，它就一定是色带，不能是那种格子状的；只有退出来以后才能变成卡片"）----
        // 三条硬规则：
        //   ① 落笔那一刻：**没收干净的一律收回色线**——包括"正在张开的半路"
        //      （只冻结不拉回的话，张开动画会自己走完，写着写着就变成卡片了——这正是
        //       用户二轮里说的"偶尔还是会退化成卡片"）。已经完全展开（≥0.999）的保持不动。
        //   ② 整笔期间：冻结（不张不收）。
        //   ③ 抬手之后：进"余温"，且**必须让指针离开判定区一次**，再停回来（并距抬手 >
        //      RailRestMs），才允许重新张开——写字间歇的停顿不再把卡片弹出来。
        bool drawingNow = _host.IsDrawingNow;
        double now = _host.NowMs;
        if (drawingNow && !_railWasDrawing)
        {
            _railRequireLeave = true;
            _railEnterAtMs = _railExitAtMs = double.NegativeInfinity;
            if (_rail.Value < 0.999f) _rail.To(0f, Tokens.RailMs);
        }
        if (!drawingNow && _railWasDrawing) _railStrokeEndMs = now;
        _railWasDrawing = drawingNow;
        if (drawingNow)
        {
            _railEnterAtMs = _railExitAtMs = double.NegativeInfinity;
            return;
        }

        // 穿透：上带**永远保持收起的那条色线**，不许张成设置条
        //（2026-10-02 用户口径：点穿透只是把它"收起来"，不是整条消失——面板高度不变，
        //  贴边隐藏露出来的还是它；但也不再像别的格子那样张着设置条）。
        // 进穿透那一下已经在 OnStateChanged 里启动折叠动画；这里兜住"之后又被谁强行张开"
        //（测试钩子、以及悬停意图残留），并让那两个计时器失效。
        if (_host.State.PassThrough)
        {
            _railHover = false;
            _railEnterAtMs = _railExitAtMs = double.NegativeInfinity;
            if (_rail.Value >= 0.5f) _rail.To(0f, Tokens.RailMs);
            return;
        }

        // 正在拖滑条：一直开着，不参与悬停那套计时
        // （手滑到轨道外面一点点不该让设置条收掉——拖到一半收掉是最气人的一种）
        if (_sliderDragging)
        {
            _railEnterAtMs = _railExitAtMs = double.NegativeInfinity;
            _rail.To(1f, Tokens.RailMs);
            return;
        }

        // 触摸没有悬停：手指点在**面板任意处**（点工具格也算）就把设置条张开，并保持一段
        // （松手后 2.5s 内不收）——不然触摸用户只能去点那条色线（10 像素），很难点中
        // （2026-10-05 用户实测："点击图标色带不会展开，必须点色带位置"，触摸屏上太麻烦）。
        if (now < _railTouchHoldUntilMs)
        {
            _railEnterAtMs = _railExitAtMs = double.NegativeInfinity;
            _rail.To(1f, Tokens.RailMs);
            return;
        }

        if (_railHover)
        {
            // 写字余温 + "离开一次"硬规则（见上面 ③）：抬手后马上停回来也不弹。
            if (_railRequireLeave || now - _railStrokeEndMs < Tokens.RailRestMs)
            {
                _railEnterAtMs = double.NegativeInfinity;
                return;
            }
            _railExitAtMs = double.NegativeInfinity;
            // **正在收时指针回来：立刻反着张开**（2026-10-09 沉稳档的对偶）。
            // 以前要等它收到 0.5 以下才肯重开（收尾 + 240ms 延迟 + 230ms 动画，最坏 ~0.7s）——
            // 手感是"我都把指针放回去了它还在收"；自检采样也会抓在动画中间（layout 判据全乱）。
            if (_rail.Running && _rail.Target < 0.5f)
            {
                _rail.To(1f, Tokens.RailMs);
                _railEnterAtMs = double.NegativeInfinity;
                return;
            }
            if (_rail.Value >= 0.5f) { _railEnterAtMs = double.NegativeInfinity; return; }
            if (double.IsNegativeInfinity(_railEnterAtMs)) _railEnterAtMs = now;
            else if (now - _railEnterAtMs >= Tokens.RailShowDelayMs) _rail.To(1f, Tokens.RailMs);
            return;
        }

        // 指针离开判定区——**只有"新的位置更新"才算数**（见 _railHoverStamp 注释）；
        // 这条同时兑现写字后的"离开一次"。
        if (!_railHover && _railHoverStamp > _railStrokeEndMs) _railRequireLeave = false;
        _railEnterAtMs = double.NegativeInfinity;
        if (_rail.Value <= 0.001f) { _railExitAtMs = double.NegativeInfinity; return; }
        if (double.IsNegativeInfinity(_railExitAtMs)) _railExitAtMs = now;
        else if (now - _railExitAtMs >= Tokens.RailHideDelayMs) _rail.To(0f, Tokens.RailMs);
    }

    /// <summary>
    /// 色线的"碰到"判定区：**按张开后的高度**算。
    ///
    /// 不这么做的话会来回抖：线一张开，它的矩形就往上长了 28 像素，
    /// 指针（还停在原来那条线的位置）立刻落到判定区外面 → 又收回去 → 再张开……
    /// </summary>
    private RectF RailZone()
    {
        var bar = BarRect();
        // ⚠ 这里以前是 `Tokens.BandHeight`（**一行**的高），图形那一格改成多行之后就短了一截：
        // 指针挪到上面那几行会被判成"离开面板"、带子当场收（用户 2026-09-20 报的 bug）。
        float h = BandBlockFull() + Tokens.RailHoverPad * 2f;
        return BandAbove()
            ? new RectF
            {
                MinX = bar.MinX, MinY = bar.MinY - BandGap - h,
                MaxX = bar.MaxX, MaxY = bar.MinY - BandGap + Tokens.RailHoverPad,
            }
            : new RectF
            {
                MinX = bar.MinX, MinY = bar.MaxY + BandGap - Tokens.RailHoverPad,
                MaxX = bar.MaxX, MaxY = bar.MaxY + BandGap + h,
            };
    }

    /// <summary>
    /// "焦点在悬浮框上"的判定区 = **主条 ∪ 设置条**（用户 2026-09-17 定的语义）。
    ///
    /// 以前只有**设置条自己那一条**算，于是老师想把鼠标从主条挪到色片上有两段路：
    /// 先碰到色线、等 120 毫秒张开、再点工具钉住，钉住了才敢把指针挪上去。
    /// 现在整块面板都算"焦点在面板上"：**指针在面板上它就张开，指针离开就收成色线**，
    /// 中间不用再点一次、也不会走两步就收回去。
    ///
    /// 注意判据用的是**主条 ∪ 色带**而不是"整个 UnionRect"：贴边隐藏时 UnionRect
    /// 会被夹到只剩 8 像素的露头，用它当判定区会让"贴边的面板"在指针没靠近时也展开。
    /// </summary>
    private RectF RailHoverZone()
    {
        var bar = BarRect();
        var rail = RailZone();
        return new RectF
        {
            MinX = MathF.Min(bar.MinX, rail.MinX),
            MinY = MathF.Min(bar.MinY, rail.MinY),
            MaxX = MathF.Max(bar.MaxX, rail.MaxX),
            MaxY = MathF.Max(bar.MaxY, rail.MaxY),
        };
    }

    /// <summary>
    /// 这一档显示哪几个色片（返回**色位编号**）。
    ///
    /// 2026-10-28 起笔的 8 个色位都是同一种东西：位置固定、默认色固定、每个都能被用户换色；
    /// 不再分“固定色片 / 自定义槽”。密度只决定显示哪几个色位：
    ///   3 格 = 红 / 黑 / 白；4–7 格 = 红 / 黑 / 蓝 / 白；8–9 格 = 红黑蓝绿黄白；10+ = 全部 8 个。
    /// 荧光笔仍用自己那张固定表（5 色）。
    /// </summary>
    private const int PenLastSlot = 7;
    private static readonly int[] NanoSwatchIdx = { 1, 0, PenLastSlot };
    private static readonly int[] MiniSwatchIdx = { 1, 0, 2, PenLastSlot };
    private static readonly int[] CompactSwatchIdx = { 1, 0, 2, 3, 4, PenLastSlot };
    private static readonly int[] FullSwatchIdx = { 0, 1, 2, 3, 4, 5, 6, PenLastSlot };
    private static readonly int[] HlSwatchIdx = CreateAllIdx(Tokens.HighlighterPalette.Length);
    private static readonly int[] HlSwatchIdx4 = { 0, 1, 2, 3 };
    private static readonly int[] HlSwatchIdx3 = { 0, 1, 2 };

    private static int[] CreateAllIdx(int n)
    {
        var a = new int[n];
        for (int i = 0; i < n; i++) a[i] = i;
        return a;
    }

    /// <summary>这一刻用的是荧光笔那张表吗（色片表 / 切色循环都看它）。</summary>
    private bool UsingHighlighterSwatches => _host != null && _host.State.Tool == Tool.Highlighter;
    private bool UsingTextSwatches => _bandCell == 7;

    /// <summary>这一刻生效的色片表（笔那张 / 荧光笔那张 / 文本那张）。</summary>
    private (string Name, Color4 Color)[] SwatchTable =>
        UsingHighlighterSwatches ? Tokens.HighlighterPalette : Tokens.Palette;

    /// <summary>
    /// 文字色带显示几格：**看当前主条实际剩多宽**（用户 2026-11-01 定的
    /// "几格取决于当前主操作条的长度"）。至少 3 格（红/黑/白），够宽才给第 4 格自定义。
    /// </summary>
    private int TextSwatchCountNow
    {
        get
        {
            // 用**展开后的整条宽**判断，不用动画中的宽度：否则色带张开到一半
            // 会从 3 格跳成 4 格，看着像闪了一下（和色带张开动画同一条经验）。
            float avail = ExpandedWidth() - BarInset() * 2f - TextSizeReserve - ActionReserve;
            const float minCell = 34f;
            return avail >= minCell * 4 + 4f * 3
                ? 4 : 3;
        }
    }

    private static readonly int[] TextSwatchIdx3 = { 0, 1, 2 };
    private static readonly int[] TextSwatchIdx4 = { 0, 1, 2, 3 };

    private int[] SwatchIdx
    {
        get
        {
            int n = VisibleCount();
            if (UsingHighlighterSwatches)
                return n <= 3 ? HlSwatchIdx3 : n <= 5 ? HlSwatchIdx4 : HlSwatchIdx;
            if (UsingTextSwatches)
                return TextSwatchCountNow >= 4 ? TextSwatchIdx4 : TextSwatchIdx3;
            if (n <= 3) return NanoSwatchIdx;
            return Density switch
            {
                BandDensity.Minimal => MiniSwatchIdx,
                BandDensity.Compact => CompactSwatchIdx,
                _ => FullSwatchIdx,
            };
        }
    }
    private int SwatchCount => SwatchIdx.Length;
    private Color4 SwatchColor(int i)
    {
        int idx = SwatchIdx[i];
        if (UsingTextSwatches)
        {
            var textColors = _host?.State.TextSwatchColors;
            return textColors != null && idx >= 0 && idx < textColors.Length
                ? textColors[idx] : SwatchTable[idx].Color;
        }
        if (UsingHighlighterSwatches)
        {
            var hl = _host?.State.HighlighterSwatchColors;
            return hl != null && idx >= 0 && idx < hl.Length
                ? hl[idx] : SwatchTable[idx].Color;
        }
        var colors = _host?.State.PenSwatchColors;
        return colors != null && idx >= 0 && idx < colors.Length
            ? colors[idx] : SwatchTable[idx].Color;
    }

    private void ActivateSwatch(int i)
    {
        int slot = SwatchIdx[i];
        if (UsingTextSwatches)
        {
            // 和画笔同一套：已经是这个颜色 → 再点打开取色板改这一格；
            // 否则只选这一格（只影响下一次输入，不改已经选中的文字）。
            if (SameColor(_host.State.TextColor, SwatchColor(i)))
            {
                _host.Commands.BeginTextColorPick(slot);
                OpenTextColorPicker(slot);
            }
            else _host.Commands.SelectTextSwatch(slot);
            return;
        }
        if (UsingHighlighterSwatches)
        {
            // 荧光笔也是：已经是这一格 → 再点打开它的取色板；否则只选色。
            if (_host.State.HighlighterSwatchSelected == slot) OpenHighlighterColorPicker(slot);
            else _host.Commands.SelectHighlighterSwatch(slot);
            return;
        }

        // 已经是这一格 → 再点一次 = 换这个色位的颜色；否则只选色。
        if (_host.State.PenSwatchSelected == slot) OpenPenColorPicker(slot);
        else _host.Commands.SelectPenSwatch(slot);
    }

    /// <summary>
    /// **已经是它了，再点一下 = 换下一个颜色**（用户 2026-09-27 定的）。
    ///
    /// 老师用着笔想换个色，原来是"把指针挪到色带上、瞄准某个色片"（还得先等色带张开）；
    /// 现在直接在工具格上连点就行——**手不用离开那一格**。荧光笔同理。
    ///
    /// 三条规矩：
    ///   · 循环范围 = **色带上看得见的那排色片**（`SwatchIdx`）：所见即所得，不会切到一个
    ///     色带上没有的颜色；色片的高亮圈就是"我现在是哪个色"的指示器；
    ///   · 顺序 = 色片表顺序（常用的排前面，见 `Tokens.Palette` 的注释）；
    ///   · 当前色不在表里（比如从选中面板改过色）→ 落到**第 1 个**。
    ///
    /// ⚠ **只在"色带本来就在这一格"时才切色**（调用处的判据）：老师从图形面板点回笔那一格，
    ///   意思是"把笔拿回来"，那时候悄悄换个颜色是最气人的（同图形那一格"不动工具"的规矩）。
    /// </summary>
    private void CycleColor()
    {
        int n = SwatchCount;
        if (n == 0) return;
        var st = _host.State;

        if (UsingTextSwatches)
        {
            // 文本格连点第二下 = 换下一个文字色（只管下一次输入）。
            int atText = -1;
            for (int i = 0; i < n; i++)
                if (SameColor(SwatchColor(i), st.TextColor)) { atText = i; break; }
            ActivateSwatch((atText + 1) % n);
            Invalidate();
            return;
        }

        if (!UsingHighlighterSwatches)
        {
            int at = -1;
            for (int i = 0; i < n; i++)
                if (st.PenSwatchSelected == SwatchIdx[i]) { at = i; break; }
            // 外部改色（选中面板等）没有色位编号：按颜色值找回当前位置，
            // 这样“点笔格换下一个色”仍然从眼前这个颜色往后走，不会先跳回第一个。
            if (at < 0)
            {
                for (int i = 0; i < n; i++)
                    if (SameColor(SwatchColor(i), st.PaletteBase)) { at = i; break; }
            }
            int next = at >= 0 ? (at + 1) % n : 0;
            _host.Commands.SelectPenSwatch(SwatchIdx[next]);
            Invalidate();
            return;
        }

        int atHl = -1;
        for (int i = 0; i < n; i++)
            if (IsSwatchActive(st, i)) { atHl = i; break; }
        if (atHl < 0)
        {
            for (int i = 0; i < n; i++)
                if (SameColor(SwatchColor(i), st.PaletteBase)) { atHl = i; break; }
        }
        ActivateSwatch((atHl + 1) % n);
        Invalidate();
    }

    /// <summary>
    /// 两个颜色算不算同一个（阈值 0.02）。
    /// **色片高亮和切色找位置共用这一把尺子**——各写一份的话迟早不一致：
    /// 会出现"高亮看着在这个色上，点一下却从下一个色开始切"这种事。
    /// </summary>
    private static bool SameColor(in Color4 a, in Color4 b) =>
        MathF.Abs(a.R - b.R) < 0.02f && MathF.Abs(a.G - b.G) < 0.02f && MathF.Abs(a.B - b.B) < 0.02f;

    /// <summary>
    // [2026-10-05 用户定] `CycleSelectMode`（点选择格/再按 Ctrl+M 切矩形↔套索）已删除：
    // 爱用矩形的一直用矩形、爱用套索的一直用套索；子类型在面板上带那两段里选（见 Activate case 7）。

    /// <summary>
    /// 点了一下虚实线那一格：**三档轮流**（实线 → 虚线 → 点线 → 实线）。
    ///
    /// 和橡皮那一格"点一下换一次"是同一个约定——上带里摆不下下拉框，**点就是切**；
    /// 三档而不是两档，是因为引擎那边线型本来就是三档（见 StrokeDash），
    /// 少给一档等于把"点线"藏起来。
    ///
    /// 顺手起一次换挡动画（见 <see cref="_dashFade"/>）：**旧档要先当场记下来**，
    /// 不然命令一发、状态就变了，动画开始之后再也问不出"从哪一档来的"。
    /// </summary>
    // ---- 设置页键盘焦点（A0，2026-11-08）------------------------------------
    // 只接管“页面打开时的 Tab/方向键/Enter/Space”，不碰全局快捷键。
    // 键位/焦点语义照 WAI-ARIA APG 的 Dialog/Menu 与 Unity FocusRing：
    // Tab 循环、跳过禁用、Enter/Space 执行、焦点进视口。

    public bool HandleUiKey(int vk, bool ctrl, bool shift, bool alt, bool repeat)
    {
        // 「设置 → 快捷键」录入态优先吃所有按键（包括 Ctrl/Alt 组合）：Esc 取消 / Backspace 清空。
        if (_moreOpen && _morePage == MorePage.Settings && _hotkeyRecordIndex >= 0)
            return HandleHotkeyRecordingKey(vk, ctrl, shift, alt, repeat);
        if (!_moreOpen || _morePage != MorePage.Settings || ctrl || alt) return false;
        EnsureUiActions();
        BuildSettingsFocusTargets();

        switch (vk)
        {
            case 0x09 /*Tab*/:
                if (shift) _focusRing.MovePrev(); else _focusRing.MoveNext();
                break;
            case 0x26 /*Up*/: _focusRing.MoveUp(); break;
            case 0x28 /*Down*/: _focusRing.MoveDown(); break;
            case 0x25 /*Left*/: _focusRing.MoveLeft(); break;
            case 0x27 /*Right*/: _focusRing.MoveRight(); break;
            case 0x0D /*Enter*/:
            case 0x0A /*LF*/:
            case 0x20 /*Space*/:
                if (!repeat) ActivateFocusedSetting();
                break;
            default:
                return false;
        }

        _settingsFocusId = _focusRing.FocusedId;
        EnsureSettingsFocusVisible();
        _settingsFocusVisible = true;
        Invalidate();
        return true;
    }

    private void ActivateFocusedSetting()
    {
        string id = _focusRing.FocusedId;
        if (string.IsNullOrEmpty(id)) return;
        _actions.Execute(id);
        _settingsFocusId = id;
    }

    private void BuildSettingsFocusTargets()
    {
        var targets = new List<FocusTarget>(SettingsCatNames.Length + Rows.Length + 3);
        foreach (var cat in SettingsNavOrder)
            targets.Add(new FocusTarget(SettingsNavActionId((int)cat), SettingsNavItemRect((int)cat), true));
        if (_settingsCat == SettingsCategory.Toolbar)
        {
            for (int t = 0; t < 2; t++)
            {
                var r = RectFromUi(ToolbarSubTabRect(t));
                if (!r.IsEmpty) targets.Add(new FocusTarget(ToolbarSubTabActionId(t), r, true));
            }
        }
        for (int i = 0; i < Rows.Length; i++)
        {
            var rect = MoreRowRect(i);
            if (rect.IsEmpty) continue;
            targets.Add(new FocusTarget(RowActionId(Rows[i].Kind), rect, !IsGrayRow(i)));
        }
        if (BarsSectionShown())
        {
            var lockRect = RectFromUi(EnsureBarsGeometry().LockSwitch);
            if (!lockRect.IsEmpty) targets.Add(new FocusTarget(BarsLockActionId, lockRect, true));
        }
        _focusRing.SetTargets(targets, _settingsFocusId);
    }

    private RectF RectForFocusId(string id)
    {
        if (string.IsNullOrEmpty(id)) return RectF.Empty;
        for (int c = 0; c < SettingsCatNames.Length; c++)
            if (string.Equals(SettingsNavActionId(c), id, StringComparison.Ordinal))
                return SettingsNavItemRect(c);
        if (_settingsCat == SettingsCategory.Toolbar)
            for (int t = 0; t < 2; t++)
                if (string.Equals(ToolbarSubTabActionId(t), id, StringComparison.Ordinal))
                    return RectFromUi(ToolbarSubTabRect(t));
        for (int i = 0; i < Rows.Length; i++)
            if (string.Equals(RowActionId(Rows[i].Kind), id, StringComparison.Ordinal))
            {
                var r = MoreRowRect(i);
                if (r.IsEmpty) return RectF.Empty;
                return new RectF
                {
                    MinX = r.MinX + 6f, MinY = r.MinY + 2f,
                    MaxX = r.MaxX - 6f, MaxY = r.MaxY - 2f,
                };
            }
        if (string.Equals(BarsLockActionId, id, StringComparison.Ordinal) && BarsSectionShown())
            return RectFromUi(EnsureBarsGeometry().LockSwitch);
        return RectF.Empty;
    }

    private void EnsureSettingsFocusVisible()
    {
        string id = _focusRing.FocusedId;
        if (string.IsNullOrEmpty(id)) return;
        // 左栏分类固定可见，不要拿它去滚右栏。
        if (id.StartsWith("more.settings.nav.", StringComparison.Ordinal)) return;

        var r = RectForFocusId(id);
        if (r.IsEmpty) return;
        var vp = SettingsViewportRect();
        const float margin = 8f;
        if (r.MinY < vp.MinY + margin)
            ScrollSettingsTo(_settingsScroll - (vp.MinY + margin - r.MinY));
        else if (r.MaxY > vp.MaxY - margin)
            ScrollSettingsTo(_settingsScroll + (r.MaxY - (vp.MaxY - margin)));
    }

    private void DrawSettingsFocusRing(ID2D1DeviceContext ctx)
    {
        var r = RectForFocusId(_focusRing.FocusedId);
        if (r.IsEmpty) return;
        var rr = new RoundedRectangle(
            new Vortice.RawRectF(r.MinX - 1f, r.MinY - 1f, r.MaxX + 1f, r.MaxY + 1f), 5f, 5f);
        ctx.DrawRoundedRectangle(rr, Brush(ctx, Tokens.Accent), 1.5f);
    }

    private void ResetSettingsFocus()
    {
        _settingsFocusId = null;
        _settingsFocusVisible = false;
        _focusRing.Clear();
    }

    private void EnsurePenPickerBitmaps(ID2D1DeviceContext ctx)
    {
        float dpi = _host?.DpiScale ?? 1f;
        int svPix = Math.Max(2, (int)MathF.Round(PenPickSv * dpi));
        int hueW = Math.Max(2, (int)MathF.Round(PenPickHue * dpi));
        int hueH = svPix;
        if (_penPickSvBmp != null && _penPickSvPix == svPix
            && MathF.Abs(_penPickBmpHue - _penPickH) < 0.002f
            && _penPickHueBmp != null && _penPickHuePix == hueW) return;

        _penPickSvBmp?.Dispose(); _penPickSvBmp = null;
        _penPickHueBmp?.Dispose(); _penPickHueBmp = null;
        var props = new BitmapProperties1(
            new PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Ignore), 96f, 96f, BitmapOptions.None);

        var svBuf = new byte[svPix * svPix * 4];
        for (int y = 0; y < svPix; y++)
            for (int x = 0; x < svPix; x++)
            {
                var c = Hsv.ToRgb(_penPickH, x / (svPix - 1f), 1f - y / (svPix - 1f));
                int o = (y * svPix + x) * 4;
                svBuf[o] = (byte)(c.B * 255f); svBuf[o + 1] = (byte)(c.G * 255f);
                svBuf[o + 2] = (byte)(c.R * 255f); svBuf[o + 3] = 255;
            }
        var hSv = GCHandle.Alloc(svBuf, GCHandleType.Pinned);
        try { _penPickSvBmp = ctx.CreateBitmap(new SizeI(svPix, svPix), hSv.AddrOfPinnedObject(), (uint)(svPix * 4), props); }
        finally { hSv.Free(); }

        var hueBuf = new byte[hueW * hueH * 4];
        for (int y = 0; y < hueH; y++)
        {
            var c = Hsv.ToRgb(y / (hueH - 1f), 1f, 1f);
            for (int x = 0; x < hueW; x++)
            {
                int o = (y * hueW + x) * 4;
                hueBuf[o] = (byte)(c.B * 255f); hueBuf[o + 1] = (byte)(c.G * 255f);
                hueBuf[o + 2] = (byte)(c.R * 255f); hueBuf[o + 3] = 255;
            }
        }
        var hHue = GCHandle.Alloc(hueBuf, GCHandleType.Pinned);
        try { _penPickHueBmp = ctx.CreateBitmap(new SizeI(hueW, hueH), hHue.AddrOfPinnedObject(), (uint)(hueW * 4), props); }
        finally { hHue.Free(); }

        _penPickSvPix = svPix; _penPickHuePix = hueW; _penPickBmpHue = _penPickH;
    }

    private void DrawPenColorPicker(ID2D1DeviceContext ctx, in UiState st)
    {
        var p = PenPickerRect();
        DrawCard(ctx, p, 10f);
        EnsurePenPickerBitmaps(ctx);

        var sv = PenPickerSvRect();
        var hue = PenPickerHueRect();
        if (_penPickSvBmp != null)
            ctx.DrawBitmap(_penPickSvBmp, new Vortice.RawRectF(sv.MinX, sv.MinY, sv.MaxX, sv.MaxY),
                           1f, InterpolationMode.Linear, null, null);
        if (_penPickHueBmp != null)
            ctx.DrawBitmap(_penPickHueBmp, new Vortice.RawRectF(hue.MinX, hue.MinY, hue.MaxX, hue.MaxY),
                           1f, InterpolationMode.Linear, null, null);
        ctx.DrawRectangle(new Vortice.RawRectF(sv.MinX, sv.MinY, sv.MaxX, sv.MaxY), Brush(ctx, BorderCol), 1f);
        ctx.DrawRectangle(new Vortice.RawRectF(hue.MinX, hue.MinY, hue.MaxX, hue.MaxY), Brush(ctx, BorderCol), 1f);

        // SV 游标 + 色相线。
        float sx = sv.MinX + _penPickS * (sv.MaxX - sv.MinX);
        float sy = sv.MinY + (1f - _penPickV) * (sv.MaxY - sv.MinY);
        ctx.DrawEllipse(new Ellipse(new Vector2(sx, sy), 5.5f, 5.5f), Brush(ctx, new Color4(1f, 1f, 1f, 1f)), 2f);
        ctx.DrawEllipse(new Ellipse(new Vector2(sx, sy), 7f, 7f), Brush(ctx, new Color4(0f, 0f, 0f, 0.55f)), 1f);
        float hy = hue.MinY + _penPickH * (hue.MaxY - hue.MinY);
        ctx.DrawLine(new Vector2(hue.MinX + 1f, hy), new Vector2(hue.MaxX - 1f, hy),
                     Brush(ctx, new Color4(1f, 1f, 1f, 1f)), 2f);

        // 当前色预览 + 十六进制。荧光笔先做一次“高亮化”，预览里看到的就是会画出来的基色。
        var picked = Hsv.ToRgb(_penPickH, _penPickS, _penPickV);
        var shown = _pickerHighlighter ? InkPalette.HighlighterBase(picked) : picked;
        var prev = PenPickerPreviewRect();
        var prevR = new RoundedRectangle(new Vortice.RawRectF(prev.MinX, prev.MinY, prev.MaxX, prev.MaxY), 6f, 6f);
        ctx.FillRoundedRectangle(prevR, Brush(ctx, shown));
        ctx.DrawRoundedRectangle(prevR, Brush(ctx, BorderCol), 1f);
        var hexRect = PenPickerHexRect();
        var hb = new RoundedRectangle(
            new Vortice.RawRectF(hexRect.MinX, hexRect.MinY, hexRect.MaxX, hexRect.MaxY), 5f, 5f);
        if (_hexEditing)
        {
            ctx.FillRoundedRectangle(hb, Brush(ctx, new Color4(
                Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, _hexSelectAll ? 0.18f : 0.10f)));
            ctx.DrawRoundedRectangle(hb, Brush(ctx, Tokens.Accent), 1.2f);
        }
        else
        {
            // 平时也带一圈细边：让老师一眼看出这是可点的输入框，不是静态读数。
            ctx.DrawRoundedRectangle(hb, Brush(ctx, BorderCol), 1f);
        }
        _widgets.Text(ctx, _hexEditing ? "#" + _hexBuffer : Hex(shown),
                      hexRect, 11f, Brush(ctx, InkCol), center: true);

        // 吸管按钮。文字取色时不做吸管（吸管写回的是笔的色位），改成一句“文字色”。
        var eye = PenPickerEyeRect();
        var eyeR = new RoundedRectangle(new Vortice.RawRectF(eye.MinX, eye.MinY, eye.MaxX, eye.MaxY), 7f, 7f);
        if (!_pickerText)
        {
            ctx.FillRoundedRectangle(eyeR, Brush(ctx, _dark ? Tokens.HoverDark : Tokens.HoverLight));
            ctx.DrawRoundedRectangle(eyeR, Brush(ctx, BorderCol), 1f);
            _widgets.Text(ctx, "吸管", eye, 12f, Brush(ctx, InkCol));
        }
        else
        {
            ctx.DrawRoundedRectangle(eyeR, Brush(ctx, BorderCol), 1f);
            _widgets.Text(ctx, "文字色", eye, 11.5f, Brush(ctx, MutedCol));
        }

        // ---- 右栏：常用色 + 最近（荧光笔再多一段 5 档浓度）-------------------
        float rx = p.MinX + PenPickRightX;
        float rw = PenPickRightW;
        _widgets.Text(ctx, "常用",
                      new RectF { MinX = rx, MinY = p.MinY + PenPickPad, MaxX = rx + 60f, MaxY = p.MinY + PenPickPad + 15f },
                      11f, Brush(ctx, InkCol), center: false);

        for (int i = 0; i < PickerCommonCount; i++)
        {
            var r = PenPickerCommonRect(i);
            var color = PickerCommonColor(i);
            var rr = new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 4f, 4f);
            ctx.FillRoundedRectangle(rr, Brush(ctx, color));
            ctx.DrawRoundedRectangle(rr, Brush(ctx, BorderCol), 1f);
            if (SameColor(color, shown))
            {
                var ring = new Vortice.RawRectF(r.MinX - 2f, r.MinY - 2f, r.MaxX + 2f, r.MaxY + 2f);
                ctx.DrawRoundedRectangle(new RoundedRectangle(ring, 6f, 6f), Brush(ctx, Tokens.Accent), 1.5f);
            }
        }

        float recentHeaderY = p.MinY + PickerRecentHeaderY;
        float recentY = p.MinY + PickerRecentY;
        float divY = recentHeaderY - 6f;
        ctx.DrawLine(new Vector2(rx, divY), new Vector2(rx + rw, divY), Brush(ctx, BorderCol), 1f);

        _widgets.Text(ctx, "最近",
                      new RectF { MinX = rx, MinY = recentHeaderY, MaxX = rx + 60f, MaxY = recentHeaderY + 15f },
                      11f, Brush(ctx, InkCol), center: false);

        var recent = _pickerHighlighter ? st.RecentHighlighterColors : st.RecentPenColors;
        int n = Math.Min(recent?.Length ?? 0, 8);
        if (n == 0)
        {
            _widgets.Text(ctx, "暂无",
                          new RectF { MinX = rx, MinY = recentY, MaxX = rx + 60f, MaxY = recentY + PenPickCell },
                          9f, Brush(ctx, MutedCol), center: false);
        }
        for (int i = 0; i < n; i++)
        {
            var r = PenPickerRecentRect(i);
            var rr = new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 4f, 4f);
            ctx.FillRoundedRectangle(rr, Brush(ctx, recent[i]));
            ctx.DrawRoundedRectangle(rr, Brush(ctx, BorderCol), 1f);
            if (SameColor(recent[i], shown))
            {
                var ring = new Vortice.RawRectF(r.MinX - 2f, r.MinY - 2f, r.MaxX + 2f, r.MaxY + 2f);
                ctx.DrawRoundedRectangle(new RoundedRectangle(ring, 6f, 6f), Brush(ctx, Tokens.Accent), 1.5f);
            }
        }

        if (_pickerHighlighter)
        {
            int selectedSlot = _penPickerSlot;
            int selectedLevel = st.HighlighterSwatchOpacity != null
                && selectedSlot >= 0 && selectedSlot < st.HighlighterSwatchOpacity.Length
                ? st.HighlighterSwatchOpacity[selectedSlot] : 2;

            // 左栏底部：透明度滑条（5 个吸附档）。**不是 5 个色块**，一眼就是滑条。
            float opHeaderY = p.MinY + PenPickOpacityHeaderY;
            _widgets.Text(ctx, "透明度",
                          new RectF
                          {
                              MinX = p.MinX + PenPickPad, MinY = opHeaderY,
                              MaxX = p.MinX + PenPickPad + 80f, MaxY = opHeaderY + 12f,
                          }, 9f, Brush(ctx, MutedCol), center: false);

            var track = PenPickerOpacityTrackRect();
            float left = track.MinX + 6f, right = track.MaxX - 6f;
            float cy = (track.MinY + track.MaxY) * 0.5f;
            ctx.DrawLine(new Vector2(left, cy), new Vector2(right, cy), Brush(ctx, BorderCol), 4f);

            float kx = left + (right - left) * (selectedLevel / 4f);
            ctx.DrawLine(new Vector2(left, cy), new Vector2(kx, cy), Brush(ctx, Tokens.Accent), 3f);

            for (int lv = 0; lv < 5; lv++)
            {
                float tx = left + (right - left) * (lv / 4f);
                ctx.FillEllipse(new Ellipse(new Vector2(tx, cy), lv == selectedLevel ? 2.4f : 1.6f,
                                                                  lv == selectedLevel ? 2.4f : 1.6f),
                                Brush(ctx, lv == selectedLevel ? Tokens.Accent : MutedCol));
            }

            float alpha = InkEngine.InkPalette.HighlighterOpacityLevels[selectedLevel];
            ctx.FillEllipse(new Ellipse(new Vector2(kx, cy), 6.5f, 6.5f),
                            Brush(ctx, new Color4(1f, 1f, 1f, 1f)));
            ctx.FillEllipse(new Ellipse(new Vector2(kx, cy), 6.5f, 6.5f),
                            Brush(ctx, new Color4(shown.R, shown.G, shown.B, alpha)));
            ctx.DrawEllipse(new Ellipse(new Vector2(kx, cy), 6.5f, 6.5f), Brush(ctx, BorderCol), 1.5f);

            // 右栏底部：文字预览——白底上先写“高亮预览”，再把当前色按这一档 alpha 盖上去。
            // 比左右两半色条直观：老师看到的是“字被高亮后”的样子。
            float py = p.MinY + PickerPreviewY;
            var pv = new Vortice.RawRectF(rx, py, rx + rw, py + 20f);
            ctx.FillRectangle(pv, Brush(ctx, new Color4(0.99f, 0.99f, 0.98f, 1f)));
            _widgets.Text(ctx, "高亮预览",
                          new RectF { MinX = rx + 6f, MinY = py, MaxX = rx + rw - 6f, MaxY = py + 20f },
                          11f, Brush(ctx, new Color4(0.12f, 0.15f, 0.20f, 1f)), center: true);
            var translucent = new Color4(shown.R, shown.G, shown.B, alpha);
            ctx.FillRectangle(pv, Brush(ctx, translucent));
            ctx.DrawRectangle(pv, Brush(ctx, BorderCol), 1f);
        }
    }

    private void CycleDash()
    {
        var cur = _host.State.Dash;
        var next = cur switch
        {
            StrokeDash.Solid => StrokeDash.Dashed,
            StrokeDash.Dashed => StrokeDash.Dotted,
            _ => StrokeDash.Solid,
        };
        _dashFadeFrom = cur;
        _dashFade.Jump(0f);
        _dashFade.To(1f, Tokens.RailMs);
        _host.Commands.SetDash(next);
        Invalidate();
    }

    private void ActivateSegment(int i)
    {
        // 色带上的动静也算"离开了那一格"：双击序列断掉（同 `Activate` 里那一句）。
        _lastSelCellClickMs = double.NegativeInfinity;
        switch (_bandCell)
        {
            case 6:                       // 面积擦 / 整笔擦 —— 引擎里是**两个工具**
                _host.Commands.SetTool(i == 0 ? Tool.PixelEraser : Tool.Eraser);
                break;
            case 8:                       // 矩形框选 / 自由套索
                _host.Commands.SetSelectMode(i == 0 ? SelectMode.Rect : SelectMode.Lasso);
                break;
            case 10:                      // 图形那一格：三行拉平编号，顺序见 ShapeRows
                {
                    var picked = ShapeToolAt(i);
                    // **同一个图形格再点一次 = 换一档**。只对三种图形这样，别的照旧"再点=选中它"：
                    //   · 抛物线：换开口方向（用户 2026-09-20 定："选中框的抛物线按钮取消，
                    //     我不打算从这个转开口" → 朝向改到**画之前**定）；
                    //   · 直线：换线型（用户 2026-09-20 定："点击直线的图标，它会变成虚线，
                    //     再点击变成点虚线，再点击又变成直线……这样就省了好几个空间格"）；
                    //   · 棱柱 / 棱锥 / 棱台：换底面几边形（用户 2026-09-20 定："我想想能不能做成
                    //     像直线切换那样切换三四五六"）。**三格各记各的档**（换谁只动谁），
                    //     判据只有 `ShapeSpec.HasSideCount` 一处——加棱锥 / 棱台时这里差点漏掉。
                    if (picked == Tool.Line && _host.State.Tool == Tool.Line)
                        _host.Commands.CycleLineDash();
                    // **坐标系：换"要不要网格"**（用户 2026-09-24："我打算把它挪到图形里面的那个
                    // 坐标系……点一下切换成网格，点一下网格没了"）。
                    // 原来这一档在「更多」抽屉里（"坐标系网格"那一行），挪到这一格之后
                    // **和抛物线/直线/双曲线一样是"同一个格再点一次换一档"**——一致，而且
                    // 画之前手指就在这一格上，不用再去抽屉里找。
                    // 落盘只看"改的是不是新画的默认值"（返回值 0 = 是；改已画的对象不算偏好）。
                    else if (picked == Tool.Coordinate && _host.State.Tool == Tool.Coordinate)
                    {
                        if (_host.Commands.ToggleCoordGrid() == 0) SavePrefs();
                    }
                    else if (ShapeSpec.HasSideCount(picked) && _host.State.Tool == picked)
                        _host.Commands.CycleSolidSides();
                    else
                        _host.Commands.SetTool(picked);
                }
                break;
            case 9:                       // 截图：[截图][隐藏窗口截图]（"粘贴图片"已挪到右端的动作按钮）
                // 名字照微信那套（8.3.1）；**点哪一段就用哪种截法进屋**——
                // 段本身是"入口"：`EnterCapture` 一进去就整屏灰下来（详见 IEngineCommands）。
                // 以前点格子就只把工具选中、什么都不发生，"仿微信仿得不像"就是这条。
                _host.Commands.SetCaptureHideInk(i == 1);
                _host.Commands.EnterCapture();
                break;
        }
    }

    // ---- 档位与钉住（「更多」面板「工具条」那一组在用）--------------------

    private int ProfileIndex() => (int)_profile;

    /// <summary>主条 ＋ 上带。</summary>
    private RectF PanelRect()
    {
        var bar = BarRect();
        var band = BandRect();
        if (band.MaxY - band.MinY < 2f) return bar;
        return new RectF
        {
            MinX = bar.MinX, MinY = Math.Min(bar.MinY, band.MinY),
            MaxX = bar.MaxX, MaxY = Math.Max(bar.MaxY, band.MaxY),
        };
    }

    private static bool IsToggleRow(Row kind)
        => kind is Row.DarkTheme or Row.AutoHide
           or Row.Pressure or Row.Taper or Row.Predict or Row.Privacy or Row.RestoreInk or Row.PptAutoSave
           or Row.AutoStart or Row.FileOpenWith or Row.DesktopShortcuts or Row.PageEdge
           or Row.PageBarIdleFade or Row.CanvasTopmost;

    private bool IsToggleRow(int i) => IsToggleRow(Rows[i].Kind);

    /// <summary>
    /// **自检用**：这一行到底有没有画开关。
    ///
    /// 为什么专门开一个出口：2026-10-07 加「精细笔迹」那一行时，
    /// 我把行、位置、状态、点击、落盘全接好了，**唯独漏了把它加进 <see cref="IsToggleRow"/>**
    /// —— 于是**标签画出来了、开关没画**，用户看到的是"这一行怎么没有开关"。
    ///
    /// 而当时的自检只做"点一下 → 状态翻转"，**点击判定看的是整行矩形**，
    /// 所以开关画没画它都能过 —— **测试没盖住真正错的地方**。
    /// 现在把"有没有开关"变成一条可断言的事实：以后加开关行漏掉这一处，自检就会红。
    /// </summary>
    internal bool IsToggleRowForTest(int i) => IsToggleRow(i);

    /// <summary>自检用：按标签问"这一行有没有开关"（找不到标签返回 false）。</summary>
    internal bool IsToggleRowByLabelForTest(string label)
    {
        for (int i = 0; i < Rows.Length; i++)
            if (Rows[i].Label == label) return IsToggleRow(i);
        return false;
    }

    /// <summary>
    /// 这一行现在是不是压暗（点了没反应）。
    /// 来源：表里写死的（检查更新还没做）＋ 「触控手势 = 仅单指书写」时下方 9 个手势行。
    /// </summary>
    private bool IsGrayRow(int i)
        => Rows[i].Gray || IsGestureRowDisabled(Rows[i].Kind, _host?.State ?? default);

    private static bool IsGestureRowDisabled(Row kind, in UiState st)
    {
        if (st.TouchGesturesOn) return false;
        return kind is Row.LongPressSelect or Row.TwoFingerPinch
            or Row.TwoFingerVerticalAnno or Row.TwoFingerVerticalBoard
            or Row.TwoFingerHorizontal or Row.TwoFingerRadial
            or Row.ThreeFingerAction or Row.FourFingerAction or Row.PalmErase;
    }

    /// <summary>底纹三档的名字（0/1/2），和引擎那边的取值一一对应。</summary>
    private static readonly string[] PatternNames = { "无", "方格", "横线" };
    /// <summary>
    /// 底纹间距的档位（逻辑像素）。**五档**（2026-09-27 用户："间距可以档位，但需要多几档"）：
    /// 20 最细（密集格子当坐标纸）、40 是默认（＝引擎默认值，出厂就在正中间）、96 最粗（当横线纸）。
    /// ⚠ 引擎那边夹在 8～240 之间（`Engine.SetBoardPatternFromUi`），这几个值都在里面。
    /// ⚠ **最多六档**：档位点是竖排的（点距 5、段高只有 26），第七个就漏出段外了。
    /// </summary>
    private static readonly float[] PatternSteps = { 20f, 30f, 40f, 64f, 96f };

    private static string PatternName(int p) =>
        PatternNames[Math.Clamp(p, 0, PatternNames.Length - 1)];

    // ---- UI 动作表：设置行（A0）--------------------------------------------

    /// <summary>把设置行和左侧分类注册成稳定 Action。重复调用安全。</summary>
    private void EnsureUiActions()
    {
        if (_actionsReady) return;
        _actionsReady = true;

        foreach (var row in Rows)
        {
            var kind = row.Kind;
            _actions.Register(new UiAction
            {
                Id = RowActionId(kind),
                Label = row.Label,
                Hint = row.Hint,
                Kind = RowActionKind(kind),
                IsEnabled = () =>
                {
                    int i = RowIndex(kind);
                    return i >= 0 && !IsGrayRow(i);
                },
                IsChecked = IsToggleRow(kind)
                    ? () =>
                    {
                        int i = RowIndex(kind);
                        return i >= 0 && IsOn(i);
                    }
                    : null,
                Execute = () =>
                {
                    int i = RowIndex(kind);
                    if (i >= 0) LegacyActivateRow(i);
                },
            });
        }

        for (int c = 0; c < SettingsCatNames.Length; c++)
        {
            int cat = c;
            _actions.Register(new UiAction
            {
                Id = SettingsNavActionId(cat),
                Label = SettingsCatNames[cat],
                Kind = UiActionKind.Navigate,
                Execute = () => ScrollSettingsToCategory((SettingsCategory)cat),
            });
        }

        for (int t = 0; t < 2; t++)
        {
            int tab = t;
            _actions.Register(new UiAction
            {
                Id = ToolbarSubTabActionId(tab),
                Label = ToolbarSubTabLabels[tab],
                Kind = UiActionKind.Navigate,
                Execute = () => SetToolbarSubTab(tab),
            });
        }

        for (int code = 0; code <= 7; code++)
        {
            int c = code;
            var info = HubTileInfo(c);
            _actions.Register(new UiAction
            {
                Id = HubActionId(c),
                Label = info.Label,
                Hint = info.Hint,
                Kind = UiActionKind.Command,
                IsEnabled = () => HubTileInfo(c).Enabled,
                Execute = () => ActivateHub(c),
            });
        }
        foreach (int code in new[] { NoiseTileCode, DocCamTileCode, HelpTileCode, PluginsTileCode })
        {
            int c = code;
            var info = HubTileInfo(c);
            _actions.Register(new UiAction
            {
                Id = HubActionId(c),
                Label = info.Label,
                Hint = info.Hint,
                Kind = UiActionKind.Command,
                IsEnabled = () => HubTileInfo(c).Enabled,
                Execute = () => ActivateHub(c),
            });
        }

        for (int i = 0; i < MoreBottomTiles.Length; i++)
        {
            int idx = i;
            var info = MoreBottomTiles[idx];
            _actions.Register(new UiAction
            {
                Id = BottomActionId(idx),
                Label = info.Label,
                Hint = info.Hint,
                Kind = UiActionKind.Command,
                Execute = () => ActivateBottom(idx),
            });
        }

        RegisterLogAction(MoreHitLogNote, "问题描述", "写一句遇到的问题；上传/导出会带上它");
        RegisterLogAction(MoreHitLogUpload, "上传日志", "把运行日志传到云端，方便开发排查");
        RegisterLogAction(MoreHitLogExport, "导出 ZIP", "只打包日志，不联网");
        RegisterLogAction(MoreHitLogOlder, "包含更早日志", "连同上一次启动的日志一起打包");
        RegisterLogAction(MoreHitLogGroup, "复制群号", "复制反馈 QQ 群号");
        RegisterLogAction(MoreHitLogGroupUrl, "复制加群链接", "复制能直接唤起 QQ 的加群短链");
        RegisterLogAction(MoreHitLogQr, "群二维码", "整屏显示二维码，手机扫码加群");

        _actions.Register(new UiAction
        {
            Id = BarsLockActionId,
            Label = "上课时锁定条位置",
            Hint = "开启后上课时防误拖；在「工具栏 → 浮动条布局」仍可直接拖动调整",
            Kind = UiActionKind.Toggle,
            IsChecked = () => _host?.State.Bars.LockedInClass == true,
            Execute = ToggleBarsLock,
        });
        RegisterToolbarPresetResetAction();
    }

    private void RegisterToolbarPresetResetAction()
    {
        _actions.Register(new UiAction
        {
            Id = PresetResetActionId,
            Label = "恢复本方案默认",
            Hint = "只把当前教学方案恢复为默认外观，不影响其它教学方案和全局设置",
            Kind = UiActionKind.Command,
            Execute = ResetActiveSubjectProfile,
        });
    }

    private void RegisterLogAction(int hit, string label, string hint)
    {
        _actions.Register(new UiAction
        {
            Id = LogActionId(hit),
            Label = label,
            Hint = hint,
            Kind = UiActionKind.Command,
            Execute = () => ActivateLog(hit),
        });
    }

    private static int RowIndex(Row kind)
    {
        for (int i = 0; i < Rows.Length; i++)
            if (Rows[i].Kind == kind) return i;
        return -1;
    }

    private static string RowActionId(Row kind) => kind switch
    {
        Row.DarkTheme => "settings.general.darkTheme",
        Row.AutoHide => "settings.general.autoHide",
        Row.UiSize => "settings.general.uiSize",
        Row.PageEdge => "settings.general.pageEdge",
        Row.BarOnlyPpt => "settings.general.barOnlyPpt",
        Row.CanvasTopmost => "settings.courseware.canvasTopmost",
        Row.PageBarIdleFade => "settings.courseware.pageBarIdleFade",
        Row.Language => "settings.general.language",
        Row.AutoStart => "settings.general.autoStart",
        Row.FileOpenWith => "settings.general.fileOpenWith",
        Row.DesktopShortcuts => "settings.general.desktopShortcuts",
        Row.Pressure => "settings.writing.pressure",
        Row.PressureCurve => "settings.writing.pressureCurve",
                Row.Taper => "settings.writing.taper",
        Row.Predict => "settings.writing.predict",
        Row.TouchMode => "settings.writing.touchMode",
        Row.RestoreInk => "settings.ink.restoreInk",
        Row.PptAutoSave => "settings.ink.pptAutoSave",
        Row.HistoryDays => "settings.ink.historyDays",
        Row.AiApi => "settings.ai.api",
        Row.BackupAll => "settings.backup.backupAll",
        Row.RestoreAll => "settings.backup.restoreAll",
        Row.ExportConfig => "settings.backup.exportConfig",
        Row.ImportConfig => "settings.backup.importConfig",
        Row.Privacy => "settings.backup.privacy",
        Row.WheelPpt => "settings.gestures.wheelPpt",
        Row.WheelBoard => "settings.gestures.wheelBoard",
        Row.WheelDesktop => "settings.gestures.wheelDesktop",
        Row.TwoFingerVerticalAnno => "settings.gestures.twoFingerVerticalAnno",
        Row.TwoFingerVerticalBoard => "settings.gestures.twoFingerVerticalBoard",
        Row.TwoFingerHorizontal => "settings.gestures.twoFingerHorizontal",
        Row.TwoFingerRadial => "settings.gestures.twoFingerRadial",
        Row.ThreeFingerAction => "settings.gestures.threeFinger",
        Row.LongPressSelect => "settings.gestures.longPress",
        Row.TwoFingerPinch => "settings.gestures.twoFingerPinch",
        Row.FourFingerAction => "settings.gestures.fourFinger",
        Row.PalmErase => "settings.gestures.palmErase",
        _ => "settings.unknown." + kind,
    };

    private static UiActionKind RowActionKind(Row kind) => kind switch
    {
        Row.UiSize or Row.BarOnlyPpt or Row.HistoryDays or Row.Language => UiActionKind.Choice,
        Row.AiApi or Row.PressureCurve => UiActionKind.Navigate,
        Row.WheelPpt or Row.WheelBoard or Row.WheelDesktop or Row.TouchMode
            or Row.TwoFingerVerticalAnno or Row.TwoFingerVerticalBoard or Row.TwoFingerHorizontal
            or Row.TwoFingerRadial or Row.ThreeFingerAction or Row.LongPressSelect
            or Row.TwoFingerPinch or Row.FourFingerAction or Row.PalmErase => UiActionKind.Choice,
        _ when IsToggleRow(kind) => UiActionKind.Toggle,
        _ => UiActionKind.Command,
    };

    private void ActivateRow(int i)
    {
        EnsureUiActions();
        int idx = Math.Clamp(i, 0, Rows.Length - 1);
        if (IsGrayRow(idx)) return;
        _actions.Execute(RowActionId(Rows[idx].Kind));
    }

    /// <summary>「手势与滚轮」行点击：按当前 State 循环到下一档，写 Profile 偏好并立即推给引擎。</summary>
    private void ActivateGestureWheelRow(Row kind)
    {
        var st = _host?.State ?? default;
        string key;
        string value;
        switch (kind)
        {
            case Row.WheelPpt:
                key = TouchGesturePrefs.WheelPptKey;
                value = TouchGesturePrefs.Store(TouchGesturePrefs.NextWheelPpt(st.WheelPpt));
                break;
            case Row.WheelBoard:
                key = TouchGesturePrefs.WheelBoardKey;
                value = TouchGesturePrefs.Store(TouchGesturePrefs.NextWheelBoard(st.WheelBoard));
                break;
            case Row.WheelDesktop:
                key = TouchGesturePrefs.WheelDesktopKey;
                value = TouchGesturePrefs.Store(TouchGesturePrefs.NextWheelDesktop(st.WheelDesktop));
                break;
            case Row.TwoFingerVerticalAnno:
                key = TouchGesturePrefs.TwoFingerVerticalAnnoKey;
                value = TouchGesturePrefs.Store(TouchGesturePrefs.NextTwoFingerVertical(st.TwoFingerVerticalAnno));
                break;
            case Row.TwoFingerVerticalBoard:
                key = TouchGesturePrefs.TwoFingerVerticalBoardKey;
                value = TouchGesturePrefs.Store(TouchGesturePrefs.NextTwoFingerVertical(st.TwoFingerVerticalBoard));
                break;
            case Row.TwoFingerHorizontal:
                key = TouchGesturePrefs.TwoFingerHorizontalKey;
                value = st.TwoFingerHorizontalFlip ? "0" : "1";
                break;
            case Row.TwoFingerRadial:
                key = TouchGesturePrefs.TwoFingerRadialKey;
                value = st.TwoFingerRadial ? "0" : "1";
                break;
            case Row.ThreeFingerAction:
                key = TouchGesturePrefs.ThreeFingerKey;
                value = TouchGesturePrefs.Store(TouchGesturePrefs.NextMultiFingerAction(st.ThreeFingerAction));
                break;
            case Row.FourFingerAction:
                key = TouchGesturePrefs.FourFingerKey;
                value = TouchGesturePrefs.Store(TouchGesturePrefs.NextMultiFingerAction(st.FourFingerAction));
                break;
            case Row.TwoFingerPinch:
                key = TouchGesturePrefs.TwoFingerPinchKey;
                value = TouchGesturePrefs.Store(TouchGesturePrefs.NextTwoFingerPinch(st.TwoFingerPinch));
                break;
            case Row.PalmErase:
                key = TouchGesturePrefs.PalmEraseKey;
                value = st.PalmEraseOn ? "0" : "1";
                break;
            case Row.LongPressSelect:
                key = TouchGesturePrefs.LongPressKey;
                value = st.LongPressSelectOn ? "0" : "1";
                break;
            default:
                return;
        }
        SaveProfileGesturePreference(key, value);
        ApplyProfileGesturePrefs(EnsureToolbarProfileSnapshot());
        Invalidate();
    }

    /// <summary>两组「恢复默认」：只清本组偏好键并重推引擎，不丢另外一组。</summary>
    private void ResetGestureWheelGroup(int group)
    {
        var p = EnsureToolbarProfileSnapshot();
        if (group == 0)
        {
            p.Preferences.Remove(TouchGesturePrefs.WheelPptKey);
            p.Preferences.Remove(TouchGesturePrefs.WheelBoardKey);
            p.Preferences.Remove(TouchGesturePrefs.WheelDesktopKey);
        }
        else
        {
            _host?.Commands.SetTouchGestures(true);
            p.Preferences[TouchGesturePrefs.ModeKey] = "gestures";
            p.Preferences.Remove(TouchGesturePrefs.LongPressKey);
            p.Preferences.Remove(TouchGesturePrefs.TwoFingerPinchKey);
            p.Preferences.Remove(TouchGesturePrefs.TwoFingerVerticalAnnoKey);
            p.Preferences.Remove(TouchGesturePrefs.TwoFingerVerticalBoardKey);
            p.Preferences.Remove(TouchGesturePrefs.TwoFingerHorizontalKey);
            p.Preferences.Remove(TouchGesturePrefs.TwoFingerRadialKey);
            p.Preferences.Remove(TouchGesturePrefs.ThreeFingerKey);
            p.Preferences.Remove(TouchGesturePrefs.ThreeFingerEraseKey);
            p.Preferences.Remove(TouchGesturePrefs.FourFingerKey);
            p.Preferences.Remove(TouchGesturePrefs.PalmEraseKey);
        }
        PersistProfileSnapshot();
        ApplyProfileGesturePrefs(p);
        Invalidate();
    }

    private static bool IsGestureWheelRow(Row kind)
        => kind is Row.WheelPpt or Row.WheelBoard or Row.WheelDesktop
           or Row.TwoFingerVerticalAnno or Row.TwoFingerVerticalBoard or Row.TwoFingerHorizontal
           or Row.TwoFingerRadial or Row.ThreeFingerAction or Row.FourFingerAction
           or Row.TwoFingerPinch or Row.PalmErase or Row.LongPressSelect;

    private void LegacyActivateRow(int i)
    {
        if (IsGrayRow(i)) return;
        if (ActivateAppearanceRow(Rows[i].Kind)) { Invalidate(); return; }
        if (IsGestureWheelRow(Rows[i].Kind)) { ActivateGestureWheelRow(Rows[i].Kind); return; }
        switch (Rows[i].Kind)
        {
            // 压感粗细（2026-10-01）：同一条规矩——引擎是权威，界面翻转后落盘。
            // 关掉是**渲染期**的：整块板立刻等宽，文档里的压力数据不动。
            case Row.Pressure:
                _host.Commands.SetPressure(!_host.State.PressureOn);
                SavePrefs();
                break;

            // 压感曲线子页（2026-12-12）：轻写/重写倍率 + Gamma + 实时预览。
            case Row.PressureCurve:
                SetMorePage(MorePage.Pressure, push: true);
                break;

            
            // 笔锋（2026-11-18）：同一条规矩——引擎是权威，界面翻转后落盘。
            // 只改**显示**：收笔变尖是渲染期的，文档里的墨迹数据不动。
            case Row.Taper:
                _host.Commands.SetTaper(!_host.State.TaperOn);
                SavePrefs();
                break;

            // 墨迹预测（2026-10-09 加；2026-10-16 起默认关）：
            // 引擎是权威，界面翻转后落盘 "predict2"（开过才写 "1"）。
            case Row.Predict:
                _host.Commands.SetPredict(!_host.State.PredictTailOn);
                SavePrefs();
                break;

            // 触摸模式（2026-10-24）：引擎持有 true=手势 / false=单指；
            // 引擎落 `touch.mode`，同时同步 Profile 的 gestures.mode，避免下次启动回到旧值。
            case Row.TouchMode:
            {
                bool gesturesOn = !_host.State.TouchGesturesOn;
                _host.Commands.SetTouchGestures(gesturesOn);
                SaveProfileGesturePreference("gestures.mode", gesturesOn ? "gestures" : "single");
                break;
            }

            // 匿名设备统计：引擎负责开关状态、设备卡上传/删除；界面只翻转开关。
            case Row.Privacy:
                _host.Commands.SetPrivacyConsent(!_host.State.PrivacyConsentOn);
                break;

            case Row.AiApi:
                if (_host?.State.AiPluginInstalled == true)
                {
                    OpenApiSettingsPage();
                }
                else
                {
                    SetMorePage(MorePage.Plugins, push: true);
                    _moreHover = MoreHitNone;
                    _morePress = -1;
                    _moreH.To(MoreTargetH(), Tokens.MoreOpenMs);
                }
                break;

            // 墨迹三条偏好（原来在「墨迹」页）：只写 `ui.*`，
            // 默认值不落盘（restoreInk 默认关只写 "1"、pptAutoSave 默认开只写 "0"、
            // historyDays 默认永久写成 null = 删项）。
            case Row.RestoreInk:
                _host.SetPref("restoreInk", _host.GetPref("restoreInk") == "1" ? null : "1");
                break;
            case Row.PptAutoSave:
                _host.SetPref("pptAutoSave", _host.GetPref("pptAutoSave") == "0" ? null : "0");
                break;
            case Row.HistoryDays:
                _host.SetPref("historyDays", _host.GetPref("historyDays") switch
                {
                    "90" => "30",
                    "30" => "7",
                    "7" => "0",
                    "0" => null,
                    _ => "90",
                });
                break;
            case Row.BackupAll:
                _host.Commands.BackupAllData();
                break;
            case Row.RestoreAll:
                _host.Commands.RestoreFromBackup();
                break;
            case Row.ExportConfig:
                _host.Commands.ExportConfig();
                break;
            case Row.ImportConfig:
                _host.Commands.ImportConfig();
                break;
            case Row.AutoStart:
                _host.Commands.SetAutoStart(!_host.State.AutoStartOn);
                break;
            case Row.FileOpenWith:
                _host.Commands.SetFileOpenWith(!_host.State.FileOpenWithOn);
                break;
            case Row.DesktopShortcuts:
                _host.Commands.SetDesktopShortcuts(!_host.State.DesktopShortcutsOn);
                break;
            // 「点击箭头」三选一：隐藏墨迹 → 清除墨迹 → 保留墨迹（穿透）。
            case Row.ClearOnArrow:
                _host.Commands.SetArrowActionMode(ArrowActionModePrefs.Next(_host.State.ArrowAction));
                SavePrefs();
                break;
            // 翻页条待机半透明：引擎持有并落盘（pageBarIdleFade），界面同步 ui.pageBarIdleFade。
            case Row.PageBarIdleFade:
                _host.Commands.SetPageBarIdleFade(!_host.State.PageBarIdleFadeOn);
                SavePrefs();
                break;
            // 白板 / PDF 窗口置顶：引擎持有并落盘（canvasTopmost），界面同步 ui.canvasTopmost。
            case Row.CanvasTopmost:
                _host.Commands.SetCanvasTopmost(!_host.State.CanvasTopmostOn);
                SavePrefs();
                break;
        }
        Invalidate();
    }

    /// <summary>
    /// 「外观 / 界面」这几行（主题、贴边、色带、界面大小、窗口透明度、边缘翻页条、语言）。
    /// 抽出来是为了让 <see cref="LegacyActivateRow"/> 保持在 120 行以下（ADR-005 D5）：
    /// 这批行的共同点很一致——要么是界面自己的偏好（SavePrefs），要么交给引擎立刻生效。
    /// 返回 true = 这一行归这里处理。
    /// </summary>
    private bool ActivateAppearanceRow(Row kind)
    {
        switch (kind)
        {
            case Row.DarkTheme:
                _dark = !_dark;
                SavePrefs();
                PushFloatingTheme();       // 浮层（操作条/小面板）也得跟着换
                return true;

            case Row.AutoHide:
                _hideEnabled = !_hideEnabled;
                _peek.Jump(1f);          // 刚打开时先给个完整的，别一开就缩起来
                SavePrefs();
                return true;

            // 界面大小（2026-10-10）：五档循环、到顶回头。引擎立刻生效（重排 + 重画），
            // 界面落盘 "uiscale"——**标准档不写项**（只写和默认不一样的，老规矩）。
            case Row.UiSize:
            {
                float next = UiScalePresets.Next(_host.UiScale);
                _host.SetPref("uiscale", UiScalePresets.StoreValue(next));
                _host.Commands.SetUiScale(next);
                SavePrefs();
                return true;
            }

            // 边缘翻页条（2026-11-25，默认开）：引擎是权威（它落 `pageEdge`、管输入小窗），
            // 界面 UI 偏好同步写 active Profile（P4a ui.pageEdge）；开了立刻能看见。
            case Row.PageEdge:
                _host.Commands.SetPageEdge(!_host.State.PageEdgeOn);
                SavePrefs();
                return true;

            // 非课件时工具栏（三档循环：保持显示 → 收球贴边 → 仅 PPT 显示 → 保持显示）。
            case Row.BarOnlyPpt:
            {
                var next = _host.State.BarIdleMode switch
                {
                    BarIdleMode.Off => BarIdleMode.StowEdge,
                    BarIdleMode.StowEdge => BarIdleMode.PptOnlyTray,
                    _ => BarIdleMode.Off,
                };
                _host.Commands.SetBarIdleMode(next);
                SavePrefs();
                return true;
            }

            // 语言（2026-11-13）：**不再点一下就直接重启**，改成常规下拉。
            // 选中只落盘 `ui.lang`；底部“重启以应用”才重启。不在当前进程里热切换：
            // 文字格式/布局缓存、帮助页、系统对话框都按启动时语言建，重启换取确定性。
            case Row.Language:
                OpenLangMenu();
                return true;

            default:
                return false;
        }
    }

    /// <summary>切档。切完要检查"当前工具还在不在这一档里"——不在就落到笔。</summary>
    private void SetProfile(Profile p)
    {
        if (_profile != p) _anchor = SavedBarPlace();   // 切档只换按钮多少：定过位置就留在原地，没定过回 Profile 锚点
        _profile = p;
        if (_profileSnapshot != null)
        {
            if (p == Profile.Mini) _profileSnapshot.BaseTemplate = "minimal";
            else if (string.Equals(_profileSnapshot.BaseTemplate, "minimal", StringComparison.OrdinalIgnoreCase))
                _profileSnapshot.BaseTemplate = UiProfileStartup.IsLegacy(_profileSnapshot.Id) ? "legacy" : "default";
        }
        _barPlan.Valid = false;
        _toolbarUi.Invalidate();
        ClampSettingsScroll();          // 自定义档会多出宫格，内容高度变了
        if (PosOf(CellForTool(_host.State.Tool)) < 0)
            _host.Commands.SetTool(Tool.Pen);
        _hover = -1;
        _press = -1;
        SavePrefs();
        Invalidate();
    }

    /// <summary>钉住 / 取消钉住。只有鼠标和「更多」是安全项；其余工具都开放取消。</summary>
    private void TogglePin(int cell)
    {
        // 下标越界在这里直接挡住：命中编号一旦串段（历史上真发生过一次），
        // 这里是最后一道防线——界面组件不该因为一个下标把小命丢给引擎的异常阶梯。
        if (cell <= 0 || cell >= Cells.Length) return;
        if (!CanUnpin(cell)) return;
        _pinned[cell] = !_pinned[cell];
        SetProfile(Profile.Custom);
    }

    private bool _moreOpen;
    private readonly Anim _more;          // 0 = 关、1 = 全开（兼遮罩透明度）
    private readonly Anim _moreH;         // 面板高度：换页时动画到目标高（不跳）
    private MorePage _morePage => _pageHost?.Current != null
        ? MorePageFromId(_pageHost.Current.Id)
        : MorePage.Home;
    private SettingsCategory _settingsCat = SettingsCategory.Toolbar;

    private enum SettingsCategory
    {
        Toolbar = 0,        // 工具栏
        Courseware = 1,     // 课件与白板
        Writing = 2,        // 书写
        GesturesWheel = 3,  // 手势与滚轮
        QuickRadial = 4,    // 快捷呼出
        Hotkeys = 5,        // 快捷键
        General = 6,        // 外观与常规（含 AI 服务入口）
        Backup = 7,         // 数据与隐私
    }

    private readonly struct SettingsRowGroupSpec
    {
        public readonly string Title;
        public readonly Row[] Rows;

        public SettingsRowGroupSpec(string title, params Row[] rows)
        {
            Title = title;
            Rows = rows;
        }
    }

    // ---- 设置页分组卡片尺度（逻辑像素，2026-12-29 方案 B）---------------------
    private const float SettingsGroupHeadH = 22f;
    private const float SettingsGroupGap = 14f;
    private const float SettingsCardPadX = 12f;
    private const float SettingsCardPadY = 4f;
    private const float SettingsContentBottomPad = 8f;

    // ---- 设置 → 快捷键（可视化改键）-----------------------------------------
    private static readonly (bool IsGlobal, KeyAction Action, string Label)[] HotkeyRows =
    {
        (true, KeyAction.TogglePassThrough, "穿透开关（退出回画笔）"),
        (true, KeyAction.RadialPalette, "呼出盘"),
        (true, KeyAction.ToolPen, "全局呼出画笔"),
        (true, KeyAction.ToolEraser, "全局呼出橡皮"),
        (true, KeyAction.ToggleBoard, "全局开关白板"),
        (true, KeyAction.ToolCapture, "全局截图"),
        (true, KeyAction.Quit, "退出"),
        (false, KeyAction.ToolPen, "画笔"),
        (false, KeyAction.CycleColor, "切换颜色"),
        (false, KeyAction.ToolHighlighter, "荧光笔"),
        (false, KeyAction.ToolLaser, "激光笔"),
        (false, KeyAction.ToolEraser, "橡皮擦"),
        (false, KeyAction.ToolMarquee, "选择"),
        (false, KeyAction.ToolCapture, "截图"),
        (false, KeyAction.ToggleBoard, "白板"),
        (false, KeyAction.ToggleFreeze, "定格（锁住笔迹）"),
        (false, KeyAction.Clear, "清空当前页"),
        (false, KeyAction.Undo, "撤销"),
        (false, KeyAction.Redo, "重做"),
        (false, KeyAction.Copy, "复制"),
        (false, KeyAction.Paste, "粘贴"),
    };
    private const int HotkeyGlobalCount = 7;
    private const float HotkeyRowH = 40f;
    private const float AnnotationHotkeyRowH = 82f;
    private const float HotkeyInfoH = 26f;
    private const float HotkeyBtnSize = 28f;
    private const float HotkeyBtnGap = 6f;
    private const int MoreHitHotkeyRowBase = 600;
    private const int MoreHitHotkeyClearBase = 640;
    private const int MoreHitHotkeyResetBase = 680;
    private const int MoreHitHotkeysResetAll = 720;
    private const int MoreHitHotkeyScopeBase = 740;

    private int _hotkeyRecordIndex = -1;
    private readonly HotkeyFeedback _hotkeyFeedback = new();

    /// <summary>快捷键页最近一次操作的反馈。</summary>
    private sealed class HotkeyFeedback
    {
        public string Text = "";
        public bool IsError;
        /// <summary>说的是哪一行（-1 = 不针对某行）。顶部那行提示滚下去就看不见，
        /// 所以凡是点某一行引起的成败，都要写在那一行上。</summary>
        public int Row = -1;
        /// <summary>正在录的这个键，录到以后顺手勾上「全局生效」（从小框点进来的录入）。</summary>
        public bool PendingScope;

        public void Set(string text, bool isError, int row = -1)
        {
            Text = text ?? "";
            IsError = isError;
            Row = row;
        }

        public void Clear() => Set("", false);
    }

    /// <summary>设置页右侧是**一整页连续内容**（不是一分类一页）：滚轮/拖动上下滑，
    /// 左侧分类只是"跳到哪一段"。所以滚动位置是页面级状态，不是分类级。</summary>
    private float _settingsScroll;
    private bool _settingsScrollDrag;
    private float _settingsFlingVy;
    private bool _settingsFlingActive;
    private double _settingsFlingLastMs;

    // 设置页双指纵滑（2026-11-07）：设置页是 UI 模态，触摸按下先被 UI 吃掉，
    // 引擎的 TouchGestures 收不到；所以在这里用 PointerId 自己记两根手指。
    private readonly Dictionary<uint, Vector2> _settingsTouches = new();
    private bool _settingsTouchGesture;
    private bool _settingsTouchAxisLocked;
    private bool _settingsTouchScrolling;
    private Vector2 _settingsTouchStartMid;
    private Vector2 _settingsTouchLastMid;
    private double _settingsTouchLastMs;
    private float _settingsTouchVy;

    // ---- UI 动作表（A0，2026-11-08）----------------------------------------
    // 先把设置行的“标题/说明/开关/执行”收成一份；旧 switch 保留为 LegacyActivateRow，
    // 双跑通过后再逐行删。不是第二套命令系统：Execute 仍调原来的业务方法。
    private readonly UiActionTable _actions = new();
    private bool _actionsReady;
    private readonly FocusRing _focusRing = new();
    private string _settingsFocusId;
    private bool _settingsFocusVisible;

    // A1：页面栈由 PageHost 管；现有绘制/命中仍读 _morePage，两者通过 SetMorePage 同步。
    private PageHost _pageHost;

    /// <summary>设置页右侧可视高度（逻辑像素）。面板高稳定，不随分类跳。</summary>
    private const float SettingsBodyH = 476f;
    internal static float SettingsBodyHeightOverrideForTest = 0f;

    private static readonly string[] SettingsCatNames =
        { "工具栏", "课件与白板", "书写", "手势与滚轮", "快捷呼出", "快捷键", "外观与常规", "数据与隐私" };

    /// <summary>左栏从上到下的次序：恢复清爽的 8 项分类。</summary>
    private static readonly SettingsCategory[] SettingsNavOrder =
    {
        SettingsCategory.Toolbar, SettingsCategory.Courseware, SettingsCategory.Writing,
        SettingsCategory.GesturesWheel, SettingsCategory.QuickRadial, SettingsCategory.Hotkeys,
        SettingsCategory.General, SettingsCategory.Backup,
    };

    private static readonly Row[] SettingsToolbarRows =
        { Row.AutoHide, Row.BarOnlyPpt };
    private static readonly Row[] SettingsCoursewareRows =
        { Row.PageBarIdleFade, Row.CanvasTopmost, Row.PptAutoSave, Row.RestoreInk, Row.HistoryDays };
    private static readonly Row[] SettingsWritingRows =
        { Row.Pressure, Row.PressureCurve, Row.Taper, Row.Predict, Row.ClearOnArrow };
    private static readonly Row[] SettingsGestureRows =
        { Row.WheelPpt, Row.WheelBoard, Row.WheelDesktop,
          Row.TouchMode,
          Row.LongPressSelect, Row.TwoFingerPinch, Row.TwoFingerVerticalAnno,
          Row.TwoFingerVerticalBoard, Row.TwoFingerHorizontal, Row.TwoFingerRadial,
          Row.ThreeFingerAction, Row.FourFingerAction, Row.PalmErase };
    private static readonly Row[] SettingsGeneralRows =
        { Row.DarkTheme, Row.UiSize, Row.Language,
          Row.AutoStart, Row.FileOpenWith, Row.DesktopShortcuts, Row.AiApi };
    private static readonly Row[] SettingsBackupRows =
        { Row.ExportConfig, Row.ImportConfig, Row.BackupAll, Row.RestoreAll, Row.Privacy };

    private static readonly SettingsRowGroupSpec[] SettingsToolbarGroups =
        { new("行为与隐藏", Row.AutoHide, Row.BarOnlyPpt) };
    private static readonly SettingsRowGroupSpec[] SettingsCoursewareGroups =
        { new("放映与板书", Row.PageBarIdleFade, Row.CanvasTopmost, Row.PptAutoSave, Row.RestoreInk, Row.HistoryDays) };
    private static readonly SettingsRowGroupSpec[] SettingsWritingGroups =
        { new("笔迹与压感", Row.Pressure, Row.PressureCurve, Row.Taper, Row.Predict, Row.ClearOnArrow) };
    private static readonly SettingsRowGroupSpec[] SettingsGeneralGroups =
    {
        new("外观", Row.DarkTheme, Row.UiSize, Row.Language),
        new("系统与扩展", Row.AutoStart, Row.FileOpenWith, Row.DesktopShortcuts, Row.AiApi),
    };
    private static readonly SettingsRowGroupSpec[] SettingsBackupGroups =
    {
        new("配置与备份", Row.ExportConfig, Row.ImportConfig, Row.BackupAll, Row.RestoreAll),
        new("隐私", Row.Privacy),
    };

    private static Row[] SettingsRows(SettingsCategory cat) => cat switch
    {
        SettingsCategory.Toolbar => SettingsToolbarRows,
        SettingsCategory.Courseware => SettingsCoursewareRows,
        SettingsCategory.Writing => SettingsWritingRows,
        SettingsCategory.GesturesWheel => SettingsGestureRows,
        SettingsCategory.General => SettingsGeneralRows,
        SettingsCategory.Backup => SettingsBackupRows,
        _ => Array.Empty<Row>(),
    };
    private int _moreHover = MoreHitNone;
    private int _morePress = -1;
    private string _hubHint = "";         // 启动器状态行的临时提示（点置灰格/预留格时写）

    // ---- 语言下拉（2026-11-13）-----------------------------------------------
    // 参考 WinUI 3 ComboBox 的 flyout：点行展开、当前项打勾、点外面只收起、
    // 选中只改偏好，底部“重启以应用”才真正重启。不再点一下直接重启。
    private bool _langMenuOpen;
    private int _langMenuHover = -1;      // 绝对项下标 / MoreHitLangApply
    private int _langMenuPress = -1;      // 按下时的命中码（抬起比对同一个）
    private int _langMenuScroll;          // 第一项可见下标（可见行数不够时滚动）
    private Vector2 _langMenuPressPos;
    private int _langMenuScrollAtPress;
    private bool _langMenuDragged;

    /// <summary>面板两页：启动器（主页）/ 设置子页。**没有页签**——底栏与返回箭头导航。</summary>
    private enum MorePage { Home = 0, Settings = 1, Help = 2, Log = 3, Api = 4, Recent = 5, Plugins = 6, Pressure = 7 }

    // 尺度（逻辑像素）。tile 76、底栏同款；面板宽 = min(640, 55% 工作宽)。
    // 规矩见《规范-功能卡.md》§二/§3.4。
    private const float MorePad = 20f;
    /// <summary>启动器主页左右内边距：比子页的 MorePad 再多 8px，标题栏与内容左右齐平。</summary>
    private const float HubPadX = 28f;
    private const float MoreHeaderH = 44f;
    private const float MoreGroupGap = 14f;
    private const float MoreGroupHeadH = 24f;
    private const float MoreTile = 76f;
    private const float MoreTileGap = 10f;
    private const float MoreStatusH = 20f;
    private const float MoreProfileH = 34f;
    private const float MoreChipH = 40f;
    private const float MoreChipGap = 8f;
    private const int MoreChipCols = 6;
    private const float MoreRowH = 44f;
    private const float MoreSwitchW = 44f;
    private const float MoreSwitchH = 26f;
    private const float MoreCloseSize = 44f;
    private const float MoreProfileGap = 8f;
    private const float MoreChipTopGap = 10f;

    // 「最近文档」页（2026-11-16 合并入口）：三组各最多 4 条。行高/行距归 MorePanel.cs 的
    // 页面几何常量管（RecentPageRowH / RecentPageRowGap），这里不再有主页那一条的尺寸。
    /// <summary>钉住宫格有几行（按 Cells 数量算；加新格不会再把后面的组头顶穿）。</summary>
    private static int MoreChipRows
        => Math.Max(1, (Cells.Length - 1 + MoreChipCols - 1) / MoreChipCols);
    private static float MoreChipBlockH
        => MoreChipRows * MoreChipH + (MoreChipRows - 1) * MoreChipGap;

    // 命中编号：一整块用**一个整数**编码；绘制/命中/执行都读同一个号。
    private const int MoreHitNone = -1;
    private const int MoreHitInside = 0;      // 面板空白：吃掉，但不关面板
    private const int MoreHitClose = 1;
    private const int MoreHitBack = 2;        // 设置子页返回启动器
    private const int MoreHitProfile = 20;    // 20..22（档位）
    private const int MoreHitChip = 30;       // 30+cell（钉住宫格；只有自定义档显示）
    private const int MoreHitRow = 60;        // 60+Rows 下标（设置子页的行）
    private const int MoreHitTile = 140;      // 140+启动器格子（0..5：计时/点名/分组 保存/打开/回放）
    private const int MoreHitBottom = 200;    // 200+底栏（0..4：设置/日志/检查更新/重启/退出）
    private const int MoreHitRecentPageRow = 220;  // 220..231「最近文档」页：section*4 + row（避开 200..204 与 300+）
    private const int MoreHitLogNote = 300;   // 「日志与反馈」：问题输入框
    private const int MoreHitLogUpload = 301; // 上传日志
    private const int MoreHitLogExport = 302; // 只导出 zip
    private const int MoreHitLogOlder = 303;  // 包含更早日志
    private const int MoreHitLogGroup = 304;  // 复制反馈 QQ 群号（2026-11-03）
    private const int MoreHitLogGroupUrl = 305; // 复制加群链接（2026-11-03）
    private const int MoreHitLogQr = 306;       // 整屏显示群二维码（2026-11-03）
    private const int MoreHitSettingsNav = 320; // 320+设置页左侧分类
    private const int MoreHitSettingsScroll = 340; // 设置页右侧滚动条（拖动）
    private const int MoreHitResetOrder = 350;  // 设置 → 工具栏「重置顺序」
    private const int MoreHitGesturesResetWheel = 480; // 设置 → 手势与滚轮 → 鼠标滚轮「恢复默认」
    private const int MoreHitGesturesResetTouch = 481; // 设置 → 手势与滚轮 → 触控手势「恢复默认」
    // 语言下拉：500+项下标、520 底部“重启以应用”。段位避开 Api 页的 400..459。
    private const int MoreHitLangItem = 500;
    private const int MoreHitLangApply = 520;

    // 语言下拉的尺度（逻辑像素）：行高固定，可见行数按屏幕高度算（见 LangMenuRows）。
    private const float LangMenuW = 248f;
    private const float LangMenuPad = 6f;
    private const float LangMenuHeadH = 30f;
    private const float LangMenuItemH = 32f;
    private const float LangMenuFootH = 42f;
    private static int LangMenuCount => Loc.PrefCodes.Count;

    /// <summary>
    /// 可见行数按屏幕高度算（1.3 倍界面 / 小屏时自动少露几行，改成滚动），
    /// 不再写死 8 行——否则 1366×768 + 1.3 倍下拉会盖住触发它的那一行。
    /// </summary>
    private int LangMenuRows
    {
        get
        {
            var row = MoreRowRect(RowIndex(Row.Language));
            float overhead = LangMenuPad * 2 + LangMenuHeadH + LangMenuFootH;
            float below = PanelScreen.MaxY - 8f - (row.MaxY + 6f);
            float above = row.MinY - 6f - (PanelScreen.MinY + 8f);
            float avail = MathF.Max(below, above);
            int n = (int)MathF.Floor((avail - overhead) / LangMenuItemH);
            return Math.Clamp(n, 4, Math.Min(LangMenuCount, 11));
        }
    }

    private int LangMenuScrollMax => Math.Max(0, LangMenuCount - LangMenuRows);
    private int LangMenuScrollTop => Math.Clamp(_langMenuScroll, 0, LangMenuScrollMax);
    private float LangMenuH
        => LangMenuPad * 2 + LangMenuHeadH + LangMenuRows * LangMenuItemH + LangMenuFootH;

    /// <summary>
    /// 面板宽：**启动器主页用舒展大卡片 640**（工作宽 44%，夹在 540～640，窄屏按工作宽 44%）；
    /// 其余 More 子页保持工作区 55%，夹在 560～980 逻辑像素。
    /// MoreRect() 直接调用这里，所以 Home ↔ 子页切换时宽度立刻同步。
    /// </summary>
    private float MoreWidth()
    {
        float workW = PanelWork.MaxX - PanelWork.MinX;
        if (_morePage == MorePage.Home)
            return workW > 0f ? Math.Clamp(workW * 0.44f, 540f, 640f) : 640f;
        return Math.Clamp(workW * 0.55f, 560f, 980f);
    }

    private float MoreTargetH()
    {
        // A1：页面高度优先由 PageHost 当前页的 PreferredSize 决定；
        // 旧 _morePage switch 只在 PageHost 还没建立时兜底（测试/初始化顺序）。
        var page = _pageHost?.Current;
        if (page != null && page.PreferredSize.Height > 0f)
            return page.PreferredSize.Height;
        return _morePage switch
        {
            MorePage.Home => MoreHomeH(),
            MorePage.Settings => MoreSettingsH(),
            MorePage.Log => MoreLogH(),
            MorePage.Recent => MoreRecentPageH(),
            MorePage.Plugins => 420f,
            MorePage.Pressure => MorePressureH(),
            _ => MoreHelpH(),
        };
    }

    // ---- A1：PageHost 适配（现有绘制/命中仍读 _morePage）-------------------

    private void EnsurePageHost()
    {
        if (_pageHost != null) return;
        _pageHost = new PageHost(new PageHostMetrics
        {
            WidthRatio = 0.55f,
            MinWidth = 560f,
            MaxWidth = 980f,
            DefaultHeight = 570f,
            MaxHeightMargin = 24f,
        }, () => _host?.NowMs ?? 0d);
        if (_host != null) _pageHost.Bind(_host);
        _pageHost.SetWorkArea(PanelWork);
    }

    private static string LegacyPageId(MorePage page) => page switch
    {
        MorePage.Settings => "more.settings",
        MorePage.Help => "more.help",
        MorePage.Log => "more.log",
        MorePage.Api => "more.api",
        MorePage.Recent => "more.recent",
        MorePage.Plugins => "more.plugins",
        MorePage.Pressure => "more.pressure",
        _ => "more.home",
    };

    /// <summary>
    /// 切页：先同步 PageHost 栈，再让现有 _morePage 读同一页。
    /// Home 重置栈；从 Home 进子页用 Push；子页之间切换用 Replace。
    /// </summary>
    private void SetMorePage(MorePage page, bool push)
    {
        CloseLangMenu();          // 换页/返回一律收起下拉（它属于“语言”行）
        if (_morePage == MorePage.Settings && page != MorePage.Settings)
        {
            CancelHotkeyRecording();
            _host?.Commands.SetPageBarPreview(false);
            _host?.Commands.SetRadialPreview(false, -1);
        }
        EnsurePageHost();
        if (_pageHost == null) return;

        string id = LegacyPageId(page);
        string current = _pageHost.Current?.Id;
        if (page == MorePage.Home)
        {
            if (current != id) _pageHost.Open(CreatePage(page), animate: false);
            else _pageHost.Layout();
            return;
        }

        if (current == id)
        {
            _pageHost.Layout();
            return;
        }

        IPage next = CreatePage(page);
        if (current == null) _pageHost.Open(next, animate: false);
        else if (push) _pageHost.Push(next);
        else _pageHost.Replace(next);
    }

    private static MorePage MorePageFromId(string id) => id switch
    {
        "more.settings" => MorePage.Settings,
        "more.help" => MorePage.Help,
        "more.log" => MorePage.Log,
        "more.api" => MorePage.Api,
        "more.pressure" => MorePage.Pressure,
        "more.recent" => MorePage.Recent,
        "more.plugins" => MorePage.Plugins,
        _ => MorePage.Home,
    };

    private void GoBackMorePage()
    {
        CloseLangMenu();
        CancelHotkeyRecording();
        EnsurePageHost();
        _host?.TextInput?.Commit();       // 返回前先把正在编辑的字段提交
        if (_pageHost != null && _pageHost.Count > 1)
            _pageHost.Pop();
        else
            _pageHost?.Open(CreatePage(MorePage.Home), animate: false);
    }

    // ---- 日志与反馈页 --------------------------------------------------------
    private const float LogNoteH = 58f;
    private const float LogButtonH = 44f;
    private const float LogToggleH = 36f;
    /// <summary>日志页底部"加群反馈"那一行（2026-11-03）。</summary>
    private const float LogGroupH = 42f;

    private float MoreLogH()
        => MorePad * 2 + MoreHeaderH + 10
           + 20 + LogNoteH + 12
           + 36 + LogToggleH + 14
           + LogButtonH + 12 + MoreStatusH
           + 14 + LogGroupH;

    private bool _logIncludeOlder;

    /// <summary>日志页右侧的二维码卡片（2026-11-03）：左边表单，右边一张能扫的图。</summary>
    private const float LogQrW = 190f;
    private const float LogQrGap = 16f;
    private float LogLeftRight() => MoreLeftX() + MoreContentW() - LogQrW - LogQrGap;

    private RectF LogNoteRect() => new()
    {
        MinX = MoreLeftX(), MinY = MoreHeaderRect().MaxY + 30f,
        MaxX = LogLeftRight(), MaxY = MoreHeaderRect().MaxY + 30f + LogNoteH,
    };

    private RectF LogScopeRect() => new()
    {
        MinX = MoreLeftX(), MinY = LogNoteRect().MaxY + 8f,
        MaxX = LogLeftRight(), MaxY = LogNoteRect().MaxY + 8f + 34f,
    };

    private RectF LogToggleRect() => new()
    {
        MinX = MoreLeftX(), MinY = LogScopeRect().MaxY + 8f,
        MaxX = LogLeftRight(), MaxY = LogScopeRect().MaxY + 8f + LogToggleH,
    };

    private RectF LogUploadRect()
    {
        var t = LogToggleRect();
        float w = MathF.Min(190f, (MoreContentW() - 10f) * 0.58f);
        return new RectF
        {
            MinX = t.MaxX - w, MinY = t.MaxY + 14f,
            MaxX = t.MaxX, MaxY = t.MaxY + 14f + LogButtonH,
        };
    }

    private RectF LogExportRect()
    {
        var u = LogUploadRect();
        float w = MathF.Min(150f, MoreContentW() - (u.MaxX - u.MinX) - 20f);
        return new RectF
        {
            MinX = u.MinX - 10f - w, MinY = u.MinY,
            MaxX = u.MinX - 10f, MaxY = u.MaxY,
        };
    }

    /// <summary>日志页最底下一行：加 QQ 群反馈（2026-11-03）。</summary>
    private RectF LogGroupRect()
    {
        float top = LogUploadRect().MaxY + 10f + MoreStatusH + 14f;
        return new RectF
        {
            MinX = MoreLeftX(), MinY = top,
            MaxX = MoreLeftX() + MoreContentW(), MaxY = top + LogGroupH,
        };
    }

    /// <summary>日志页右侧的二维码卡片：从备注框顶端到状态行底端。</summary>
    private RectF LogQrCardRect()
    {
        float top = LogNoteRect().MinY;
        float bottom = LogUploadRect().MaxY + 10f + MoreStatusH;
        return new RectF
        {
            MinX = MoreLeftX() + MoreContentW() - LogQrW,
            MinY = top,
            MaxX = MoreLeftX() + MoreContentW(),
            MaxY = bottom,
        };
    }

    /// <summary>那一行右端的小动作：复制群号 / 复制链接（最右）。</summary>
    private const float LogGroupBtnW = 72f;
    private const float LogGroupBtnGap = 8f;
    private RectF LogGroupUrlRect()
    {
        var g = LogGroupRect();
        return new RectF
        {
            MinX = g.MaxX - 12f - LogGroupBtnW, MinY = g.MinY + 8f,
            MaxX = g.MaxX - 12f, MaxY = g.MaxY - 8f,
        };
    }
    private RectF LogGroupCopyRect()
    {
        var u = LogGroupUrlRect();
        return new RectF
        {
            MinX = u.MinX - LogGroupBtnGap - LogGroupBtnW, MinY = u.MinY,
            MaxX = u.MinX - LogGroupBtnGap, MaxY = u.MaxY,
        };
    }

    /// <summary>
    /// 启动器主页高度（方案 B，固定值）：舒展壳 640 宽，顶部标题 ＋ 4×2 图标格（98 高、14 缝）
    /// ＋ 分隔线/版本状态行 ＋ 主系统栏（44）＋ 底端工具行（36）；底边严格留 MorePad=20。
    /// </summary>
    private float MoreHomeH() => MoreHomeFixedH();

    /// <summary>启动器主页固定高（和 <see cref="HubGridTileRect"/> / <see cref="HubBottomRect"/> 同源）。</summary>
    private float MoreHomeFixedH()
    {
        int rows = HubRows(0);
        float gridH = rows * HubTileH + Math.Max(0, rows - 1) * HubTileGap;
        return MorePad * 2f + MoreHeaderH + 12f
               + MoreGroupHeadH + 6f + gridH
               + 24f + MoreStatusH + 10f
               + HubSysPrimaryH + 12f + HubSysUtilityH + 6f;
    }

    private const float SettingsNavW = 168f;
    private const float SettingsNavItemH = 44f;
    private const float SettingsNavGap = 5f;
    private const float SettingsNavTop = 4f;
    private const float SettingsNavTextInset = 14f;

    private float SettingsContentTop()
        => MoreRect().MinY + MorePad + MoreHeaderH + 8f;

    private float SettingsViewportTop() => SettingsContentTop();
    private float SettingsViewportBottom() => MoreRect().MaxY - MorePad;
    private float SettingsViewportH()
        => MathF.Max(80f, SettingsViewportBottom() - SettingsViewportTop());
    private RectF SettingsViewportRect() => new()
    {
        MinX = SettingsContentLeft(),
        MinY = SettingsViewportTop(),
        MaxX = SettingsContentLeft() + SettingsContentW(),
        MaxY = SettingsViewportBottom(),
    };

    private float SettingsNavLeft() => MoreLeftX();
    private float SettingsContentLeft() => MoreLeftX() + SettingsNavW + 16f;
    private float SettingsContentW() => MathF.Max(120f, MoreContentW() - SettingsNavW - 16f);

    /// <summary>「工具栏」组头右侧的「重置顺序」文字按钮（所有档位都显示）。</summary>
    private RectF ResetOrderRect()
    {
        const float w = 88f, h = 20f;
        float y = SetToolHeadY() + (MoreGroupHeadH - h) * 0.5f;
        float x = SettingsContentLeft() + SettingsContentW() - w;
        return new RectF { MinX = x, MinY = y, MaxX = x + w, MaxY = y + h };
    }

    private void DrawResetOrderLink(ID2D1DeviceContext ctx)
    {
        var r = ResetOrderRect();
        const string text = "重置顺序";
        float tw = _widgets.Measure(text, 11.5f);
        var box = new RectF
        {
            MinX = r.MaxX - tw - 2f, MinY = r.MinY,
            MaxX = r.MaxX - 2f, MaxY = r.MaxY,
        };
        _widgets.Text(ctx, text, box, 11.5f,
            Brush(ctx, OrderIsDefault() ? MutedCol : Tokens.Accent), center: false);
    }

    private bool IsSettingsCategoryVisible(SettingsCategory cat) => true;

    /// <summary>当前分类页内容坐标始终从 0 开始（单分类分页，不再拼接长卷）。</summary>
    private float SettingsSectionTop(SettingsCategory cat) => 0f;

    private static float SettingsCardHeight(int rowCount)
        => SettingsCardPadY * 2f + rowCount * MoreRowH;

    private static float SettingsGroupsHeight(SettingsRowGroupSpec[] groups)
    {
        float h = 0f;
        for (int i = 0; i < groups.Length; i++)
        {
            h += SettingsGroupHeadH + SettingsCardHeight(groups[i].Rows.Length);
            if (i < groups.Length - 1) h += SettingsGroupGap;
        }
        return h + SettingsContentBottomPad;
    }

    private float SettingsToolbarGroupsTopContent()
        => MoreGroupHeadH + ToolbarSubTabBandH + EnsureToolbarSettingsGeometry().ContentHeight;

    private static int SettingsRowCategory(Row kind)
    {
        for (int c = 0; c < SettingsCatNames.Length; c++)
            if (Array.IndexOf(SettingsRows((SettingsCategory)c), kind) >= 0) return c;
        return -1;
    }

    /// <summary>在标准分组卡片里找某一行在当前分类页里的屏幕矩形（行已按卡片 12px 内边距铺满整卡宽）。</summary>
    private RectF SettingsGroupRowRect(float groupsTopContent, SettingsRowGroupSpec[] groups, Row kind)
    {
        float y = groupsTopContent;
        for (int gi = 0; gi < groups.Length; gi++)
        {
            var g = groups[gi];
            float cardTop = y + SettingsGroupHeadH;
            int idx = Array.IndexOf(g.Rows, kind);
            if (idx >= 0)
            {
                float rowTop = cardTop + SettingsCardPadY + idx * MoreRowH;
                float top = SettingsY(rowTop);
                return new RectF
                {
                    MinX = SettingsContentLeft(), MinY = top,
                    MaxX = SettingsContentLeft() + SettingsContentW(), MaxY = top + MoreRowH,
                };
            }
            y = cardTop + SettingsCardHeight(g.Rows.Length) + SettingsGroupGap;
        }
        return RectF.Empty;
    }

    /// <summary>当前分类页的总内容高度（单分类分页，只算选中的这一页）。</summary>
    private float SettingsContentH() => _settingsCat switch
    {
        SettingsCategory.Toolbar => _toolbarUi.SubTab == 1
            ? MoreGroupHeadH + ToolbarSubTabBandH + EnsureBarsGeometry().ContentHeight
            : MoreGroupHeadH + ToolbarSubTabBandH + EnsureToolbarSettingsGeometry().ContentHeight
              + SettingsGroupsHeight(SettingsToolbarGroups),
        SettingsCategory.Courseware =>
            MoreGroupHeadH + SettingsGroupsHeight(SettingsCoursewareGroups),
        SettingsCategory.Writing =>
            MoreGroupHeadH + SettingsGroupsHeight(SettingsWritingGroups),
        SettingsCategory.GesturesWheel =>
            MoreGroupHeadH + EnsureGestureWheelGeometry().ContentHeight + SettingsContentBottomPad,
        SettingsCategory.QuickRadial =>
            MoreGroupHeadH + EnsureQuickRadialGeometry().ContentHeight + SettingsContentBottomPad,
        SettingsCategory.Hotkeys => HotkeysSectionContentH(),
        SettingsCategory.General =>
            MoreGroupHeadH + SettingsGroupsHeight(SettingsGeneralGroups),
        SettingsCategory.Backup =>
            MoreGroupHeadH + SettingsGroupsHeight(SettingsBackupGroups),
        _ => 0f,
    };

    private float SettingsScrollMax()
        => MathF.Max(0f, SettingsContentH() - SettingsViewportH());

    private void ClampSettingsScroll()
        => _settingsScroll = Math.Clamp(_settingsScroll, 0f, SettingsScrollMax());

    /// <summary>内容坐标 → 屏幕坐标（右侧视口顶部 + 内容 y − 滚动）。</summary>
    private float SettingsY(float contentY)
        => SettingsViewportTop() + contentY - _settingsScroll;

    private RectF SettingsScrollbarRect() => new()
    {
        MinX = SettingsContentLeft() + SettingsContentW() + 4f,
        MinY = SettingsViewportTop(),
        MaxX = SettingsContentLeft() + SettingsContentW() + 10f,
        MaxY = SettingsViewportBottom(),
    };

    /// <summary>命中区比视觉宽一圈：触摸时 6px 的细条很难抓。</summary>
    private RectF SettingsScrollbarHitRect()
    {
        var r = SettingsScrollbarRect();
        return new RectF { MinX = r.MinX - 4f, MinY = r.MinY, MaxX = r.MaxX + 2f, MaxY = r.MaxY };
    }

    private RectF SettingsScrollThumbRect()
    {
        float max = SettingsScrollMax();
        if (max <= 0.5f) return RectF.Empty;
        var bar = SettingsScrollbarRect();
        float track = bar.MaxY - bar.MinY;
        float thumb = MathF.Max(32f, track * SettingsViewportH() / SettingsContentH());
        float t = _settingsScroll / max;
        float y = bar.MinY + t * (track - thumb);
        return new RectF { MinX = bar.MinX, MinY = y, MaxX = bar.MaxX, MaxY = y + thumb };
    }

    /// <summary>单分类分页后，左侧高亮由点选分类决定；滚动只刷新实时预览。</summary>
    private void UpdateSettingsActiveFromScroll()
    {
        SyncPageBarPreview();
        SyncRadialPreview();
    }

    /// <summary>设置页只在「工具栏 → 浮动条布局」子页签开着时让条出来给老师摆；离开或关面板立刻收起。</summary>
    private void SyncPageBarPreview()
    {
        _host?.Commands.SetPageBarPreview(_moreOpen && _morePage == MorePage.Settings && BarsSectionShown());
    }

    /// <summary>正停在「工具栏 → 浮动条布局」（离开就不再预览，也不再能拖）。</summary>
    private bool BarsSectionShown() => _settingsCat == SettingsCategory.Toolbar && _toolbarUi.SubTab == 1;

    /// <summary>顶部子页签分段条轨道（逻辑坐标）。</summary>
    private UiRect ToolbarSubTabTrackRect()
    {
        float w = MathF.Min(ToolbarSubTabW, SettingsContentW());
        return UiRect.FromXYWH(SettingsContentLeft(), SettingsY(MoreGroupHeadH), w, ToolbarSubTabTrackH);
    }

    /// <summary>第 i 个分段子页签按钮（0 = 按钮配置，1 = 浮动条布局）。</summary>
    private UiRect ToolbarSubTabRect(int i)
    {
        var track = ToolbarSubTabTrackRect();
        const float inset = 3f, gap = 2f;
        float w = MathF.Max(1f, (track.Width - inset * 2f - gap) * 0.5f);
        return UiRect.FromXYWH(track.MinX + inset + (i == 0 ? 0f : w + gap),
            track.MinY + 2f, w, MathF.Max(1f, track.Height - 4f));
    }

    private void SetToolbarSubTab(int next)
    {
        _toolbarUi.SubTab = Math.Clamp(next, 0, 1);
        _settingsScroll = 0f;
        SyncPageBarPreview();
        Invalidate();
    }

    private void DrawToolbarSubTabs(ID2D1DeviceContext ctx)
    {
        DrawSegmentPair(ctx, ToolbarSubTabTrackRect(), ToolbarSubTabRect(0), ToolbarSubTabRect(1),
            ToolbarSubTabLabels, _toolbarUi.SubTab, MoreHitToolbarSubTab0);
    }

    /// <summary>设置页「快捷呼出」分类显示实时呼出盘预览；离开或关面板立刻收起。</summary>
    private void SyncRadialPreview()
    {
        bool on = _moreOpen && _morePage == MorePage.Settings
                  && _settingsCat == SettingsCategory.QuickRadial;
        int sector = on
            ? Math.Clamp(_toolbarUi.RadialSelectedSlot, 0, RadialCatalog.SectorCount - 1)
            : -1;
        _host?.Commands.SetRadialPreview(on, sector);
    }

    private void ScrollSettingsTo(float scroll)
    {
        CloseLangMenu();                    // 设置页一滚，下拉就离开它那一行
        _settingsFocusVisible = false;      // 滚动后焦点环位置会变；下次键盘再显示
        _settingsScroll = Math.Clamp(scroll, 0f, SettingsScrollMax());
        // 正在录键的那一行滚没了就不录了：看不见提示还在悄悄等按键，下一次打字会被当成快捷键。
        if (_hotkeyRecordIndex >= 0)
        {
            var recording = HotkeyRowRect(_hotkeyRecordIndex);
            if (recording.MaxY < SettingsViewportTop() || recording.MinY > SettingsViewportBottom()) CancelHotkeyRecording();
        }
        UpdateSettingsActiveFromScroll();
        Invalidate();
    }

    /// <summary>点左侧分类：右侧只显示这一分类，滚到顶部并清掉滚动/录入/下拉态。</summary>
    private void ScrollSettingsToCategory(SettingsCategory cat)
    {
        CancelHotkeyRecording();
        CloseLangMenu();
        StopSettingsFling();
        ResetSettingsTouch();
        _settingsScrollDrag = false;
        _settingsFocusVisible = false;
        _settingsCat = cat;
        if (cat == SettingsCategory.Toolbar) _toolbarUi.SubTab = 0;
        _settingsScroll = 0f;
        SyncPageBarPreview();
        SyncRadialPreview();
        Invalidate();
    }

    /// <summary>拖动滚动条：按滑块中心映射到滚动位置。</summary>
    private void DragSettingsScrollbar(float y)
    {
        float max = SettingsScrollMax();
        if (max <= 0.5f) return;
        var bar = SettingsScrollbarRect();
        var thumb = SettingsScrollThumbRect();
        float track = bar.MaxY - bar.MinY;
        float thumbH = thumb.MaxY - thumb.MinY;
        float t = (y - bar.MinY - thumbH * 0.5f) / MathF.Max(1f, track - thumbH);
        ScrollSettingsTo(Math.Clamp(t, 0f, 1f) * max);
    }

    /// <summary>
    /// 双指纵滑（2026-11-07）：设置页是"整页连续滚动"，交给它接住；
    /// 其它界面不消费，继续走画布的双指漫游。
    /// </summary>
    public bool TouchScroll(in UiTouchScrollEvent raw)
    {
        if (!_moreOpen) return false;
        float k = PanelK;
        var e = new UiTouchScrollEvent(raw.Phase, raw.X / k, raw.Y / k, raw.Dy / k, raw.Vy / k, raw.NowMs);
        if (e.Phase == UiTouchScrollPhase.Cancel)
        {
            StopSettingsFling();
            return true;
        }

        if (_morePage == MorePage.Settings)
        {
            var vp = SettingsViewportRect();
            if (e.Phase == UiTouchScrollPhase.Begin)
            {
                StopSettingsFling();
                return true;          // 设置页是模态：消费掉，别让底下的画布跟着滚
            }
            if (e.Phase == UiTouchScrollPhase.Move)
            {
                if (vp.Contains(e.X, e.Y))
                    ScrollSettingsTo(_settingsScroll - e.Dy);
                return true;
            }
            if (e.Phase == UiTouchScrollPhase.End)
            {
                if (vp.Contains(e.X, e.Y)) StartSettingsFling(e.Vy);
                return true;
            }
            return true;
        }

        // 其它“更多”页也是模态：能滚的帮助页滚自己的内容，其余吞掉，别滚底下的画布。
        if (_morePage == MorePage.Help && e.Phase == UiTouchScrollPhase.Move)
            ScrollHelp(-e.Dy);
        return true;
    }

    private void StartSettingsFling(float vy)
    {
        if (SettingsScrollMax() <= 0.5f) { StopSettingsFling(); return; }
        if (MathF.Abs(vy) < UiTouchFling.StopVelocity) { StopSettingsFling(); return; }
        _settingsFlingVy = Math.Clamp(vy, -UiTouchFling.MaxVelocity, UiTouchFling.MaxVelocity);
        _settingsFlingActive = true;
        _settingsFlingLastMs = _host?.NowMs ?? 0;
        Invalidate();
    }

    private void StepSettingsFling()
    {
        if (!_settingsFlingActive) return;
        double now = _host?.NowMs ?? 0;
        double dt = Math.Clamp(now - _settingsFlingLastMs, 0, UiTouchFling.MaxStepMs);
        _settingsFlingLastMs = now;
        if (dt <= 0) return;
        _settingsFlingVy *= MathF.Exp(-UiTouchFling.DecayPerSecond * (float)(dt / 1000.0));
        if (MathF.Abs(_settingsFlingVy) < UiTouchFling.StopVelocity)
        {
            StopSettingsFling();
            return;
        }
        float before = _settingsScroll;
        ScrollSettingsTo(_settingsScroll - _settingsFlingVy * (float)dt);
        if (MathF.Abs(_settingsScroll - before) < 0.01f)
            StopSettingsFling();
    }

    private void StopSettingsFling()
    {
        if (!_settingsFlingActive) { _settingsFlingVy = 0f; return; }
        _settingsFlingActive = false;
        _settingsFlingVy = 0f;
        Invalidate();
    }

    // ---- 设置页双指纵滑（UI 自己记两根手指；见字段注释）----------------------

    private void ResetSettingsTouch()
    {
        _settingsTouches.Clear();
        _settingsTouchGesture = false;
        _settingsTouchAxisLocked = false;
        _settingsTouchScrolling = false;
        _settingsTouchVy = 0f;
        StopSettingsFling();
    }

    /// <summary>返回 true = 这一次按下已经归双指手势，不再走行点击。</summary>
    private bool SettingsTouchDown(in UiPointerEvent e, Vector2 p)
    {
        if (!_moreOpen || !e.FromTouch) return false;
        _settingsTouches[e.PointerId] = new Vector2(p.X, p.Y);
        if (_settingsTouches.Count < 2) return false;

        StopSettingsFling();
        _settingsTouchGesture = true;
        _settingsTouchAxisLocked = false;
        _settingsTouchScrolling = false;
        _settingsTouchVy = 0f;
        _settingsTouchStartMid = _settingsTouchLastMid = SettingsTouchMid();
        _settingsTouchLastMs = _host?.NowMs ?? 0;
        // 第二根手指加入 = 双指手势（滚页），**不是**拖动排序：把宫格拖动取消掉。
        // 不取消的话，两指先后抬起时会误触"换顺序 / 钉住"（2026-12-01 希沃触屏报障）。
        _order.PressCell = -1;
        _order.Dragging = false;
        _order.Drop = -1;
        _morePress = -1;
        _moreHover = MoreHitNone;
        Invalidate();
        return true;
    }

    /// <summary>返回 true = 这一次移动归双指手势，不再做悬停/行拖动。</summary>
    private bool SettingsTouchMove(in UiPointerEvent e, Vector2 p)
    {
        if (!_settingsTouchGesture || !e.FromTouch) return false;
        if (!_settingsTouches.ContainsKey(e.PointerId)) return true;
        _settingsTouches[e.PointerId] = new Vector2(p.X, p.Y);

        var mid = SettingsTouchMid();
        if (!_settingsTouchAxisLocked)
        {
            var total = mid - _settingsTouchStartMid;
            if (total.Length() < 10f) return true;
            if (MathF.Abs(total.X) >= MathF.Abs(total.Y) * 1.25f)
            {
                _settingsTouchAxisLocked = true;
                _settingsTouchScrolling = false;   // 横滑：不滚、也不翻页
                return true;
            }
            if (MathF.Abs(total.Y) >= MathF.Abs(total.X) * 1.25f)
            {
                _settingsTouchAxisLocked = true;
                _settingsTouchScrolling = true;
            }
            else return true;
        }

        if (!_settingsTouchScrolling)
        {
            _settingsTouchLastMid = mid;
            return true;
        }

        float dy = mid.Y - _settingsTouchLastMid.Y;
        _settingsTouchLastMid = mid;
        double dt = Math.Clamp((_host?.NowMs ?? 0) - _settingsTouchLastMs, 1, 40);
        _settingsTouchLastMs = _host?.NowMs ?? 0;
        if (MathF.Abs(dy) > 0.01f)
        {
            // 手指往下 = 内容往下 = scroll 减小；和白板 ScrollCanvasBy 的符号一致。
            if (_morePage == MorePage.Settings)
                ScrollSettingsTo(_settingsScroll - dy);
            else if (_morePage == MorePage.Help)
                ScrollHelp(-dy);
            _settingsTouchVy = Math.Clamp(dy / (float)dt, -UiTouchFling.MaxVelocity, UiTouchFling.MaxVelocity);
        }
        return true;
    }

    /// <summary>返回 true = 这一次抬起归双指手势，不再执行行点击。</summary>
    private bool SettingsTouchUp(in UiPointerEvent e)
    {
        if (!e.FromTouch) return false;
        bool tracked = _settingsTouches.Remove(e.PointerId);
        if (!_settingsTouchGesture) return false;   // 单指：让正常点击/长按收尾
        if (tracked && _settingsTouchScrolling && _settingsTouches.Count < 2)
        {
            if (_morePage == MorePage.Settings) StartSettingsFling(_settingsTouchVy);
            _settingsTouchScrolling = false;
        }
        if (_settingsTouches.Count == 0)
        {
            _settingsTouchGesture = false;
            _settingsTouchAxisLocked = false;
            _settingsTouchScrolling = false;
            _settingsTouchVy = 0f;
        }
        return true;
    }

    private Vector2 SettingsTouchMid()
    {
        Vector2 sum = Vector2.Zero;
        int n = 0;
        foreach (var p in _settingsTouches.Values) { sum += p; n++; }
        return n > 0 ? sum / n : Vector2.Zero;
    }

    private RectF SettingsNavItemRect(int i)
    {
        float x = SettingsNavLeft();
        int slot = Array.IndexOf(SettingsNavOrder, (SettingsCategory)i);
        float y = SettingsContentTop() + SettingsNavTop + slot * (SettingsNavItemH + SettingsNavGap);
        return new RectF { MinX = x, MinY = y, MaxX = x + SettingsNavW, MaxY = y + SettingsNavItemH };
    }

    private int SettingsNavAt(float x, float y)
    {
        for (int i = 0; i < SettingsCatNames.Length; i++)
            if (SettingsNavItemRect(i).Contains(x, y))
                return i;
        return -1;
    }

    /// <summary>设置子页高：**固定**（右侧连续滚动），不随当前分类跳；出图探针可临时放大以看完整页。</summary>
    private float MoreSettingsH()
        => MorePad * 2 + MoreHeaderH + 8f + (SettingsBodyHeightOverrideForTest > 0f ? SettingsBodyHeightOverrideForTest : SettingsBodyH);

    /// <summary>钉住宫格**只在自定义档**显示（用户 2026-10-02："老是占地方"）。</summary>
    

    /// <summary>面板矩形：工作区正中、夹进屏幕；高度用 `_moreH` 动画（换页不跳）。</summary>
    private RectF MoreRect()
    {
        float h = MathF.Min(_moreH.Value <= 0f ? MoreTargetH() : _moreH.Value,
                            MathF.Max(200f, (PanelWork.MaxY - PanelWork.MinY) - 16f));
        float w = MathF.Min(MoreWidth(), MathF.Max(240f, (PanelWork.MaxX - PanelWork.MinX) - 16f));
        float cx = (PanelWork.MinX + PanelWork.MaxX) * 0.5f;
        float cy = (PanelWork.MinY + PanelWork.MaxY) * 0.5f;
        var r = new RectF
        {
            MinX = cx - w * 0.5f, MinY = cy - h * 0.5f,
            MaxX = cx + w * 0.5f, MaxY = cy + h * 0.5f,
        };
        const float m = 8f;
        if (r.MinX < PanelScreen.MinX + m) { r.MaxX += PanelScreen.MinX + m - r.MinX; r.MinX = PanelScreen.MinX + m; }
        if (r.MaxX > PanelScreen.MaxX - m) { r.MinX -= r.MaxX - (PanelScreen.MaxX - m); r.MaxX = PanelScreen.MaxX - m; }
        if (r.MinY < PanelScreen.MinY + m) { r.MaxY += PanelScreen.MinY + m - r.MinY; r.MinY = PanelScreen.MinY + m; }
        if (r.MaxY > PanelScreen.MaxY - m) { r.MinY -= r.MaxY - (PanelScreen.MaxY - m); r.MaxY = PanelScreen.MaxY - m; }
        return r;
    }

    private float MoreContentW() => MoreRect().MaxX - MoreRect().MinX - MorePad * 2f;
    private float MoreLeftX() => MoreRect().MinX + MorePad;

    /// <summary>启动器主页内容左右边界（28px 大留白，和主页页头/关闭按钮齐平）。</summary>
    private float HubLeftX() => MoreRect().MinX + HubPadX;
    private float HubContentW() => MoreRect().MaxX - MoreRect().MinX - HubPadX * 2f;

    private RectF MoreHeaderRect()
    {
        float left = _morePage == MorePage.Home ? HubLeftX() : MoreLeftX();
        float width = _morePage == MorePage.Home ? HubContentW() : MoreContentW();
        return new RectF
        {
            MinX = left, MinY = MoreRect().MinY + MorePad,
            MaxX = left + width, MaxY = MoreRect().MinY + MorePad + MoreHeaderH,
        };
    }

    private RectF MoreCloseRect() => new()
    {
        MinX = MoreHeaderRect().MaxX - MoreCloseSize, MinY = MoreHeaderRect().MinY,
        MaxX = MoreHeaderRect().MaxX, MaxY = MoreHeaderRect().MinY + MoreCloseSize,
    };

    private RectF MoreBackRect() => new()
    {
        MinX = MoreHeaderRect().MinX, MinY = MoreHeaderRect().MinY,
        MaxX = MoreHeaderRect().MinX + MoreCloseSize, MaxY = MoreHeaderRect().MinY + MoreCloseSize,
    };

    // ---- 原生「设置 → 工具栏」：状态 / 布局缓存 / 交互 / 绘制 ------------------
    // 所有写操作只在点击设置控件时发生，不进 SnapshotState / RenderFrame 每帧路径。
    private static readonly string[] ToolbarControlTitles =
    {
        "显示文字", "二级栏（收起不常用工具）",
    };
    private static readonly int[] ToolbarLowFreqCells = { 4, 5, 7, 8, 9, 10, 11, 13, 15, 16 };
    private const int MoreHitToolbarLabels = 364;     // 显示文字开关
    private const int MoreHitToolbarSecondary = 365;  // 二级栏开关
    private const int MoreHitToolbarLayoutPreset = 366; // 366..370 5 套一键布局方案
    private const int MoreHitBars = 530;              // 530..565 浮动条：条 × 9 + 控件（BarPart）
    private const int MoreHitBarsEnd = MoreHitBars + 4 * BarsSettingsLayout.CodesPerBar;
    private const int MoreHitBarsLock = 566;           // 浮动条布局顶部：上课时锁定条位置
    private const int MoreHitToolbarSubTab0 = 567;     // 工具栏页顶部分段子页签：按钮配置
    private const int MoreHitToolbarSubTab1 = 568;     // 工具栏页顶部分段子页签：浮动条布局
    private const int MoreHitToolbarPresetReset = 569; // 教学方案卡右上角：恢复本方案默认
    private const string BarsLockActionId = "settings.bars.lock";
    private const string PresetResetActionId = "settings.toolbar.presetReset";
    private static readonly string[] ToolbarSubTabLabels = { "按钮配置", "浮动条布局" };
    private const float ToolbarSubTabBandH = 38f;      // 顶部分段子页签总占位：30 高 + 8 间距
    private const float ToolbarSubTabTrackH = 30f;
    private const float ToolbarSubTabW = 240f;
    private const int MoreHitToolbarRadialLabels = 389; // 呼出盘显示文字开关
    private const int MoreHitToolbarAssistiveDot = 390; // 小白点开关
    private const int MoreHitToolbarRadialReset = 391;  // 呼出盘 8 扇区恢复默认
    private const int MoreHitToolbarRadialSector = 392; // 392..399 8 扇区
    private const int MoreHitToolbarRadialPool = 460;   // 460..478 19 项可选功能池
    private const int MoreHitToolbarRadialMaster = 479; // 呼出盘总开关（2026-12-20；389..399、460..478 都占满了）

    private sealed class ToolbarSettingsUiState
    {
        /// <summary>工具栏页顶部分段子页签：0 = 按钮配置，1 = 浮动条布局。</summary>
        public int SubTab;
        public bool SyncLegacyMain;
        public int RadialSelectedSlot;
        /// <summary>无盘宿主（自检/假宿主）下 5 套学科方案的隔离内存存储；切方案时读写只走这里。</summary>
        public readonly Dictionary<string, UiProfile> MemoryProfiles = new(StringComparer.Ordinal);
        public bool GeomValid;
        public int GeomKey;
        public ToolbarSettingsGeometry Geom;
        public bool QuickValid;
        public int QuickKey;
        public QuickRadialSettingsGeometry QuickGeom;
        public BarsSettingsGeometry BarsGeom;
        public bool GestureValid;
        public int GestureKey;
        public GestureWheelGeometry GestureGeom;

        public void Invalidate()
        {
            Geom = null;
            GeomValid = false;
            GeomKey = 0;
            QuickGeom = null;
            QuickValid = false;
            QuickKey = 0;
            BarsGeom = null;
            GestureGeom = null;
            GestureValid = false;
            GestureKey = 0;
        }
    }
    private readonly ToolbarSettingsUiState _toolbarUi = new();

    private static bool IsToolbarSettingsHit(int hit)
        => hit is MoreHitToolbarLabels or MoreHitToolbarSecondary or MoreHitBarsLock
           or MoreHitToolbarSubTab0 or MoreHitToolbarSubTab1 or MoreHitToolbarPresetReset
           || (hit >= MoreHitBars && hit < MoreHitBarsEnd)
           || (hit >= MoreHitToolbarLayoutPreset && hit < MoreHitToolbarLayoutPreset + 5)
           || hit == MoreHitToolbarRadialLabels
           || hit == MoreHitToolbarAssistiveDot
           || hit == MoreHitToolbarRadialMaster
           || hit == MoreHitToolbarRadialReset
           || (hit >= MoreHitToolbarRadialSector && hit < MoreHitToolbarRadialSector + 8)
           || (hit >= MoreHitToolbarRadialPool
               && hit < MoreHitToolbarRadialPool + RadialCatalog.Candidates.Length);

    private static string ToolbarSubTabActionId(int tab)
        => tab == 1 ? "settings.toolbar.subTab1" : "settings.toolbar.subTab0";

    private static string ToolbarControlActionId(int hit) => hit switch
    {
        MoreHitToolbarLabels => "settings.toolbar.showLabels",
        MoreHitToolbarSecondary => "settings.toolbar.secondary",
        MoreHitToolbarSubTab0 => ToolbarSubTabActionId(0),
        MoreHitToolbarSubTab1 => ToolbarSubTabActionId(1),
        MoreHitToolbarPresetReset => PresetResetActionId,
        MoreHitToolbarRadialLabels => "settings.toolbar.radialLabels",
        MoreHitToolbarAssistiveDot => "settings.toolbar.assistiveDot",
        MoreHitToolbarRadialMaster => "settings.toolbar.radialPalette",
        MoreHitToolbarRadialReset => "settings.toolbar.radialReset",
        MoreHitBarsLock => BarsLockActionId,
        _ => hit >= MoreHitToolbarLayoutPreset && hit < MoreHitToolbarLayoutPreset + 5
             ? $"settings.toolbar.layoutPreset{hit - MoreHitToolbarLayoutPreset}"
             : hit >= MoreHitBars && hit < MoreHitBarsEnd
             ? $"settings.bars.{(BarKind)((hit - MoreHitBars) / BarsSettingsLayout.CodesPerBar)}.{(BarPart)((hit - MoreHitBars) % BarsSettingsLayout.CodesPerBar)}"
             : hit >= MoreHitToolbarRadialSector && hit < MoreHitToolbarRadialSector + 8
               ? $"settings.toolbar.radialSector{hit - MoreHitToolbarRadialSector}"
               : hit >= MoreHitToolbarRadialPool
                 && hit < MoreHitToolbarRadialPool + RadialCatalog.Candidates.Length
                 ? $"settings.toolbar.radialPool{hit - MoreHitToolbarRadialPool}"
                 : "settings.toolbar.control",
    };

    private static RectF RectFromUi(UiRect r) => r.IsEmpty ? RectF.Empty : new RectF
    {
        MinX = r.MinX, MinY = r.MinY, MaxX = r.MaxX, MaxY = r.MaxY,
    };

    private UiProfile EnsureToolbarProfileSnapshot()
    {
        if (_profileSnapshot == null) _profileSnapshot = BuildProfileSnapshot(null);
        _profileSnapshot.Preferences ??= new Dictionary<string, string>(StringComparer.Ordinal);
        _profileSnapshot.Surfaces ??= new Dictionary<string, UiSurfaceConfig>(StringComparer.Ordinal);
        _profileSnapshot.Overrides ??= new Dictionary<string, Dictionary<string, UiSurfaceOverride>>(StringComparer.Ordinal);
        return _profileSnapshot;
    }

    private static UiSurfaceConfig EnsureToolbarBaseSurface(UiProfile p, string id)
    {
        if (p.Surfaces.TryGetValue(id, out var cfg) && cfg != null) return cfg;
        cfg = id == "mainBar"
            ? new UiSurfaceConfig
            {
                Id = "mainBar", Template = "bar.horizontal",
                Placement = new UiPlacement { Anchor = "bottomCenter", WorkArea = true },
            }
            : new UiSurfaceConfig
            {
                Id = id, Template = "grid",
                Placement = new UiPlacement
                {
                    Anchor = "bottomCenter", AttachTo = "mainBar", Follow = true, Gap = 8f,
                },
            };
        p.Surfaces[id] = cfg;
        return cfg;
    }

    private UiSurfaceConfig BuildLegacyToolbarMainSurface()
    {
        var items = new List<string>();
        foreach (int cell in VisibleCells())
        {
            string id = ToolbarSettingsLayout.ActionIdForCell(cell);
            if (id != null) items.Add(id);
        }
        var pl = _barPlan.ActivePlacement?.Clone() ?? DefaultBarPlacement.Clone();
        return new UiSurfaceConfig
        {
            Id = "mainBar", Enabled = true,
            Template = _barPlan.DesiredVertical ? "bar.vertical" : "bar.horizontal",
            ShowLabels = _barPlan.DesiredShowLabels,
            Placement = pl,
            Items = items,
        };
    }

    private UiSurfaceConfig BuildLegacyToolbarSecondarySurface()
    {
        if (_secondaryEnabled && _secondaryConfig != null) return _secondaryConfig.Clone();
        return new UiSurfaceConfig
        {
            Id = "secondaryBar", Enabled = false, Template = "grid",
            Placement = new UiPlacement { Anchor = "bottomCenter", AttachTo = "mainBar", Follow = true, Gap = 8f },
        };
    }

    private UiSurfaceConfig ReadToolbarSurface(string surfaceId)
    {
        if (_profileSnapshot != null)
        {
            var cfg = _profileSnapshot.ResolveSurface("", surfaceId);
            if (cfg != null) return cfg;
        }
        return surfaceId == "mainBar" ? BuildLegacyToolbarMainSurface() : BuildLegacyToolbarSecondarySurface();
    }

    private int HashToolbarSurfaceSig(UiSurfaceConfig c, int h)
    {
        if (c == null) return h;
        h = h * 31 + (c.Enabled ? 1 : 0);
        h = h * 31 + (c.Template?.GetHashCode() ?? 0);
        h = h * 31 + (c.ShowLabels ? 1 : 0);
        h = h * 31 + (c.Placement?.Anchor?.GetHashCode() ?? 0);
        h = h * 31 + (c.Placement?.OffsetX.GetHashCode() ?? 0);
        h = h * 31 + (c.Placement?.OffsetY.GetHashCode() ?? 0);
        if (c.Items != null) foreach (var id in c.Items) h = h * 31 + (id?.GetHashCode() ?? 0);
        return h;
    }

    private int ToolbarSettingsSignature(float left, float width, float top,
        bool pageBarEnabled, PageZoomBarPosition pageBarPos, bool assistiveDot)
    {
        unchecked
        {
            int h = 17;
            h = h * 31 + left.GetHashCode();
            h = h * 31 + width.GetHashCode();
            h = h * 31 + top.GetHashCode();
            h = h * 31 + (pageBarEnabled ? 1 : 0);
            h = h * 31 + (int)pageBarPos;
            h = h * 31 + (assistiveDot ? 1 : 0);
            h = h * 31 + (_profileSnapshot?.GetHashCode() ?? -1);
            h = h * 31 + (_profileSnapshot?.Id?.GetHashCode() ?? 0);
            h = h * 31 + (int)_profile;
            foreach (int cell in _order.Order) h = h * 31 + cell;
            for (int i = 1; i < _pinned.Length; i++) h = h * 31 + (_pinned[i] ? 1 : 0);
            if (_profileSnapshot != null)
            {
                _profileSnapshot.Surfaces.TryGetValue("mainBar", out var mainBase);
                _profileSnapshot.Surfaces.TryGetValue("secondaryBar", out var secBase);
                h = HashToolbarSurfaceSig(mainBase, h);
                h = HashToolbarSurfaceSig(secBase, h);
            }
            else
            {
                h = h * 31 + (_barPlan.DesiredVertical ? 1 : 0);
                h = h * 31 + (_barPlan.DesiredShowLabels ? 1 : 0);
                h = h * 31 + (_secondaryEnabled ? 1 : 0);
                h = HashToolbarSurfaceSig(_secondaryConfig, h);
            }
            return h;
        }
    }

    private int QuickRadialSettingsSignature(float left, float width, float top,
        bool dotOn, string radialSectorsRaw, int selectedSlot, bool radialLabelsOn, bool radialPaletteOn)
    {
        unchecked
        {
            int h = 23;
            h = h * 31 + left.GetHashCode();
            h = h * 31 + width.GetHashCode();
            h = h * 31 + top.GetHashCode();
            h = h * 31 + (dotOn ? 1 : 0);
            h = h * 31 + (radialSectorsRaw?.GetHashCode() ?? 0);
            h = h * 31 + selectedSlot;
            h = h * 31 + (radialLabelsOn ? 1 : 0);
            h = h * 31 + (radialPaletteOn ? 1 : 0);
            return h;
        }
    }

    private static int GestureWheelSignature(float left, float width, float top)
    {
        unchecked
        {
            int h = 37;
            h = h * 31 + left.GetHashCode();
            h = h * 31 + width.GetHashCode();
            h = h * 31 + top.GetHashCode();
            return h;
        }
    }

    private ToolbarSettingsGeometry EnsureToolbarSettingsGeometry()
    {
        float left = SettingsContentLeft();
        float width = SettingsContentW();
        float top = SettingsY(MoreGroupHeadH + ToolbarSubTabBandH);
        // 工具栏页只在当前分类是 Toolbar 且停在「按钮配置」子页签时绘制/命中；几何 top 仍按当前滚动位置算。
        bool pageBarEnabled = _host == null || _host.State.PageBarEnabled;
        var pageBarPos = _host != null ? _host.State.PageBarPosition : PageZoomBarPosition.BottomLeft;
        bool assistiveDot = _host?.State.AssistiveDotOn == true;
        int key = ToolbarSettingsSignature(left, width, top, pageBarEnabled, pageBarPos, assistiveDot);
        var state = _toolbarUi;
        if (state.GeomValid && state.Geom != null && state.GeomKey == key) return state.Geom;
        var main = ReadToolbarSurface("mainBar");
        var sec = ReadToolbarSurface("secondaryBar");
        var groups = ToolbarSettingsLayout.ComputeGroups(main?.Items, sec?.Items, sec?.Enabled == true, _order.Order);
        string profileId = _profileSnapshot?.Id;
        if (string.IsNullOrEmpty(profileId)) profileId = UiProfileTemplates.SubjectIds[0];
        state.Geom = ToolbarSettingsLayout.Compute(left, width, top, groups,
            UiLayoutSolver.IsVerticalMainBar(main), main?.Placement?.Anchor ?? "bottomCenter",
            main?.ShowLabels == true, sec?.Enabled == true,
            pageBarEnabled, pageBarPos, assistiveDot, profileId);
        state.GeomKey = key;
        state.GeomValid = true;
        return state.Geom;
    }

    private QuickRadialSettingsGeometry EnsureQuickRadialGeometry()
    {
        float left = SettingsContentLeft();
        float width = SettingsContentW();
        float top = SettingsY(MoreGroupHeadH);
        var uiState = _host != null ? _host.State : default;
        bool dotOn = uiState.AssistiveDotOn;
        bool radialLabelsOn = uiState.RadialLabelsOn;
        bool radialPaletteOn = uiState.RadialPaletteOn;
        string radialRaw = uiState.RadialSectorsRaw;
        int selectedSlot = Math.Clamp(_toolbarUi.RadialSelectedSlot, 0, RadialCatalog.SectorCount - 1);
        int key = QuickRadialSettingsSignature(left, width, top, dotOn, radialRaw, selectedSlot, radialLabelsOn, radialPaletteOn);
        var state = _toolbarUi;
        if (state.QuickValid && state.QuickGeom != null && state.QuickKey == key) return state.QuickGeom;
        state.QuickGeom = QuickRadialSettingsLayout.Compute(left, width, top, dotOn, radialRaw, selectedSlot, radialLabelsOn, radialPaletteOn);
        state.QuickKey = key;
        state.QuickValid = true;
        return state.QuickGeom;
    }

    private BarsSettingsGeometry EnsureBarsGeometry()
    {
        float left = SettingsContentLeft(), width = SettingsContentW();
        float top = SettingsY(MoreGroupHeadH + ToolbarSubTabBandH);
        var g = _toolbarUi.BarsGeom;
        if (g != null && g.Left == left && g.Width == width && g.Top == top) return g;
        return _toolbarUi.BarsGeom = BarsSettingsLayout.Compute(left, width, top);
    }

    private GestureWheelGeometry EnsureGestureWheelGeometry()
    {
        float left = SettingsContentLeft();
        float width = SettingsContentW();
        float top = SettingsY(MoreGroupHeadH);
        int key = GestureWheelSignature(left, width, top);
        var state = _toolbarUi;
        if (state.GestureValid && state.GestureGeom != null && state.GestureKey == key)
            return state.GestureGeom;
        state.GestureGeom = GestureWheelLayout.Compute(left, width, top);
        state.GestureKey = key;
        state.GestureValid = true;
        return state.GestureGeom;
    }

    private void WriteToolbarMainTemplate(bool vertical)
    {
        var p = EnsureToolbarProfileSnapshot();
        EnsureToolbarBaseSurface(p, "mainBar").Template = vertical ? "bar.vertical" : "bar.horizontal";
    }

    private void WriteToolbarMainPlacement(UiPlacement placement)
    {
        var p = EnsureToolbarProfileSnapshot();
        EnsureToolbarBaseSurface(p, "mainBar").Placement = placement?.Clone() ?? new UiPlacement();
    }

    private void WriteToolbarShowLabels(bool on)
    {
        var p = EnsureToolbarProfileSnapshot();
        EnsureToolbarBaseSurface(p, "mainBar").ShowLabels = on;
        EnsureToolbarBaseSurface(p, "secondaryBar").ShowLabels = on;
    }

    private void WriteToolbarSecondaryEnabled(bool on)
    {
        var p = EnsureToolbarProfileSnapshot();
        EnsureToolbarBaseSurface(p, "secondaryBar").Enabled = on;
    }

    private void WriteToolbarItems(string surfaceId, List<string> items)
    {
        var p = EnsureToolbarProfileSnapshot();
        EnsureToolbarBaseSurface(p, surfaceId).Items = new List<string>(items);
    }

    private void WriteToolbarMainItems(List<string> items) => WriteToolbarItems("mainBar", items);

    private static void ToolbarNormalizeMainItems(List<string> mainItems, int secondaryItemCount)
    {
        mainItems.RemoveAll(id => id == UiActionIds.BarExpand);
        if (!mainItems.Contains(UiActionIds.BarBall)) mainItems.Insert(0, UiActionIds.BarBall);
        if (!mainItems.Contains(UiActionIds.ToolCursor)) mainItems.Add(UiActionIds.ToolCursor);
        mainItems.Remove(UiActionIds.PanelMore);
        mainItems.Add(UiActionIds.PanelMore);
        if (secondaryItemCount > 0) mainItems.Add(UiActionIds.BarExpand);
    }

    private static void InsertToolbarMainItem(List<string> mainItems, string actionId)
    {
        mainItems.Remove(actionId);
        int idx = mainItems.IndexOf(UiActionIds.PanelMore);
        if (idx < 0) idx = mainItems.IndexOf(UiActionIds.BarExpand);
        if (idx < 0) idx = mainItems.Count;
        mainItems.Insert(idx, actionId);
    }

    private static void ComputeMainBarLegacy(UiSurfaceConfig main, int[] fallbackOrder, Profile currentProfile,
        out bool[] pinned, out int[] order, out Profile profile)
    {
        var desired = new HashSet<int>();
        if (main?.Items != null)
            foreach (var id in main.Items)
                if (ToolbarSettingsLayout.TryCellFromAction(id, out int cell) && cell > 0) desired.Add(cell);
        desired.Add((int)Cell.Cursor);
        desired.Add((int)Cell.More);
        pinned = new bool[Cells.Length];
        for (int i = 1; i < Cells.Length; i++) pinned[i] = desired.Contains(i) || !CanUnpin(i);
        order = BuildOrderFromMainItems(main?.Items, fallbackOrder);
        bool all = true;
        for (int i = 1; i < Cells.Length; i++)
            if (!desired.Contains(i)) { all = false; break; }
        // 已是自定义档时只调顺序 / 钉回全部不自动跳「完整」，保持老手感（重置顺序测试也靠这条）。
        profile = all && currentProfile != Profile.Custom ? Profile.Full : Profile.Custom;
    }

    private void SyncToolbarLegacyMainFromBase(UiSurfaceConfig baseMain)
    {
        if (_mainBarOverrideApplied && _baseBarSaved)
        {
            ComputeMainBarLegacy(baseMain, _baseBarOrder ?? _order.Order, _baseBarProfile,
                out var basePinned, out var baseOrder, out var baseProfile);
            if (_basePinned == null) _basePinned = new bool[Cells.Length];
            Array.Copy(basePinned, _basePinned, basePinned.Length);
            _baseBarOrder = baseOrder;
            _baseBarProfile = baseProfile;
            return;
        }
        ComputeMainBarLegacy(baseMain, _order.Order, _profile, out var pinned, out var order, out var profile);
        Array.Copy(pinned, _pinned, pinned.Length);
        bool orderChanged = !SameCellOrder(_order.Order, order);
        _order.Order = order;
        if (orderChanged) ClearOrderDragState();
        _profile = profile;
    }

    private void CommitToolbarSettingsChange(bool anchorOrDirectionChanged = false)
    {
        var p = EnsureToolbarProfileSnapshot();
        var baseMain = EnsureToolbarBaseSurface(p, "mainBar");
        if (_toolbarUi.SyncLegacyMain)
        {
            SyncToolbarLegacyMainFromBase(baseMain);
            if (string.Equals(p.BaseTemplate, "minimal", StringComparison.OrdinalIgnoreCase))
                p.BaseTemplate = UiProfileStartup.IsLegacy(p.Id) ? "legacy" : "default";
        }
        if (anchorOrDirectionChanged) ForgetBarPlace();
        _toolbarUi.SyncLegacyMain = false;
        _profileStore?.TrySave(p, out _);
        SavePrefs();
        InvalidateRuntimeModeCache();
        ApplyRuntimeMode(_runtimeMode, force: true);
        if (anchorOrDirectionChanged) _anchor = null;
        // 换了方向、加了按钮或文字，放大过的批注栏可能长得伸出屏幕：收回到刚好放得下
        float cap = BarScaleCap();
        if (BarScale > 1f && BarScale > cap) ScaleBar(MathF.Max(1f, cap));
        _toolbarUi.Invalidate();
        Invalidate();
    }

    private void ActivateToolbarDirection(bool vertical)
    {
        var main = ReadToolbarSurface("mainBar");
        bool current = UiLayoutSolver.IsVerticalMainBar(main);
        if (current == vertical) return;
        var pl = ToolbarSettingsLayout.NormalizePlacement(main?.Placement, vertical);
        WriteToolbarMainTemplate(vertical);
        WriteToolbarMainPlacement(pl);
        _anchor = null;
        CommitToolbarSettingsChange(anchorOrDirectionChanged: true);
    }

    private void ActivateToolbarLabels()
    {
        var main = ReadToolbarSurface("mainBar");
        WriteToolbarShowLabels(main?.ShowLabels != true);
        CommitToolbarSettingsChange();
    }

    private void ActivateToolbarSecondary()
    {
        EnsureToolbarProfileSnapshot();
        var main = ReadToolbarSurface("mainBar");
        var sec = ReadToolbarSurface("secondaryBar");
        bool wasOn = sec?.Enabled == true;
        var mainItems = new List<string>(main?.Items ?? new List<string>());
        var secItems = new List<string>(sec?.Items ?? new List<string>());
        if (!wasOn)
        {
            if (secItems.Count == 0)
            {
                var plan = ToolbarSettingsLayout.ComputeGroups(mainItems, secItems, false, _order.Order);
                var addCells = new List<int>();
                if (_profile != Profile.Mini)
                    foreach (int cell in plan.Hidden)
                        if (!ToolbarSettingsLayout.IsLockedCell(cell) && !ToolbarSettingsLayout.IsDividerCell(cell))
                            addCells.Add(cell);
                if (addCells.Count == 0)
                {
                    foreach (int cell in ToolbarLowFreqCells)
                        if (cell > 0 && cell < Cells.Length && !ToolbarSettingsLayout.IsLockedCell(cell))
                            addCells.Add(cell);
                    bool mainChanged = false;
                    foreach (int cell in addCells)
                    {
                        string aid = ToolbarSettingsLayout.ActionIdForCell(cell);
                        if (aid != null && mainItems.Remove(aid)) mainChanged = true;
                    }
                    if (mainChanged) _toolbarUi.SyncLegacyMain = true;
                }
                foreach (int cell in addCells)
                {
                    string aid = ToolbarSettingsLayout.ActionIdForCell(cell);
                    if (aid != null && !secItems.Contains(aid)) secItems.Add(aid);
                }
            }
            ToolbarNormalizeMainItems(mainItems, secItems.Count);
            WriteToolbarMainItems(mainItems);
            WriteToolbarItems("secondaryBar", secItems);
            WriteToolbarSecondaryEnabled(true);
        }
        else
        {
            ToolbarNormalizeMainItems(mainItems, 0);
            WriteToolbarMainItems(mainItems);
            WriteToolbarSecondaryEnabled(false);
        }
        CommitToolbarSettingsChange();
    }

    private void CycleToolbarChipZone(int cell)
    {
        if (cell <= 0 || cell >= ToolbarSettingsLayout.TotalChipSlotCount
            || ToolbarSettingsLayout.IsLockedCell(cell)) return;
        var main = ReadToolbarSurface("mainBar");
        var sec = ReadToolbarSurface("secondaryBar");
        var mainItems = new List<string>(main?.Items ?? new List<string>());
        var secItems = new List<string>(sec?.Items ?? new List<string>());
        bool secOn = sec?.Enabled == true;
        var plan = ToolbarSettingsLayout.ComputeGroups(mainItems, secItems, secOn, _order.Order);
        if (!plan.TryZoneOf(cell, out var zone)) return;
        string aid = ToolbarSettingsLayout.ActionIdForCell(cell);
        if (string.IsNullOrEmpty(aid)) return;
        if (ToolbarSettingsLayout.IsDividerCell(cell))
        {
            EnsureToolbarProfileSnapshot().Preferences[UiProfilePreferences.KeyCustomDividers] = "1";
            if (zone == ToolbarSettingsZone.Main)
            {
                mainItems.Remove(aid);
                secItems.Remove(aid);
            }
            else
            {
                secItems.Remove(aid);
                InsertToolbarMainItem(mainItems, aid);
            }
        }
        else if (zone == ToolbarSettingsZone.Main)
        {
            mainItems.Remove(aid);
            if (secOn) { if (!secItems.Contains(aid)) secItems.Add(aid); }
            else secItems.Remove(aid);
            _toolbarUi.SyncLegacyMain = true;
        }
        else if (zone == ToolbarSettingsZone.Secondary)
        {
            secItems.Remove(aid);
        }
        else
        {
            secItems.Remove(aid);
            InsertToolbarMainItem(mainItems, aid);
            _toolbarUi.SyncLegacyMain = true;
        }
        int expandCount = secOn ? secItems.Count : 0;
        ToolbarNormalizeMainItems(mainItems, expandCount);
        WriteToolbarMainItems(mainItems);
        WriteToolbarItems("secondaryBar", secItems);
        CommitToolbarSettingsChange();
    }

    private void ActivateToolbarSettingsControl(int hit)
    {
        switch (hit)
        {
            case MoreHitToolbarLabels: ActivateToolbarLabels(); break;
            case MoreHitToolbarSecondary: ActivateToolbarSecondary(); break;
            case MoreHitToolbarRadialLabels: ActivateToolbarRadialLabels(); break;
            case MoreHitToolbarAssistiveDot: ActivateToolbarAssistiveDot(); break;
            case MoreHitToolbarRadialMaster: ActivateToolbarRadialMaster(); break;
            case MoreHitToolbarRadialReset: ResetToolbarRadialSectors(); break;
            case MoreHitBarsLock: ToggleBarsLock(); break;
            case MoreHitToolbarSubTab0: SetToolbarSubTab(0); break;
            case MoreHitToolbarSubTab1: SetToolbarSubTab(1); break;
            case MoreHitToolbarPresetReset: ResetActiveSubjectProfile(); break;
            default:
                if (hit >= MoreHitToolbarLayoutPreset && hit < MoreHitToolbarLayoutPreset + 5)
                    ActivateToolbarLayoutPreset(hit - MoreHitToolbarLayoutPreset);
                else if (hit >= MoreHitBars && hit < MoreHitBarsEnd)
                    ActivateBarPart((BarKind)((hit - MoreHitBars) / BarsSettingsLayout.CodesPerBar),
                        (BarPart)((hit - MoreHitBars) % BarsSettingsLayout.CodesPerBar));
                else if (hit >= MoreHitToolbarRadialSector && hit < MoreHitToolbarRadialSector + 8)
                    SelectToolbarRadialSlot(hit - MoreHitToolbarRadialSector);
                else if (hit >= MoreHitToolbarRadialPool
                         && hit < MoreHitToolbarRadialPool + RadialCatalog.Candidates.Length)
                    AssignToolbarRadialCandidate(hit - MoreHitToolbarRadialPool);
                break;
        }
    }

    private void ActivateToolbarLayoutPreset(int index)
    {
        if (index < 0 || index >= UiProfileTemplates.SubjectIds.Length) return;
        SwitchActiveProfile(UiProfileTemplates.SubjectIds[index]);
    }

    /// <summary>浮动条卡片里点了一个控件：只动这一条，别的条原样。</summary>
    private void ActivateBarPart(BarKind kind, BarPart part)
    {
        if (_host == null) return;
        var bars = _host.State.Bars;
        var look = bars.Of(kind);
        switch (part)
        {
            case BarPart.Switch or BarPart.Switch2:
                bool left = part == BarPart.Switch;
                _host.Commands.SetBarOn(kind, left, !IsBarOn(kind, left));
                // 翻页条 / 放大条的开关还跟着配置方案走：方案里也记一份，不然重启按方案又开回来
                if (kind is BarKind.Page or BarKind.Zoom)
                {
                    SetBarSwitches(_host.State.PageBarEnabled, _host.State.ZoomBarEnabled);
                    CommitToolbarSettingsChange();
                }
                break;
            case BarPart.Smaller or BarPart.Bigger:
                float scale = look.Scale + (part == BarPart.Bigger ? BarSetup.Step : -BarSetup.Step);
                if (kind == BarKind.Main) ScaleBar(scale); else _host.Commands.SetBarScale(kind, scale);
                break;
            case BarPart.Fainter or BarPart.Solider:
                _host.Commands.SetBarOpacity(kind, look.Opacity + (part == BarPart.Solider ? BarSetup.Step : -BarSetup.Step));
                break;
            case BarPart.Horizontal or BarPart.Vertical:
                bool vertical = part == BarPart.Vertical;
                if (kind == BarKind.Main) ActivateToolbarDirection(vertical);
                else _host.Commands.SetBarVertical(kind, vertical);
                break;
            case BarPart.Reset:
                _host.Commands.ResetBar(kind);
                if (kind == BarKind.Main) ResetToolbarMainPlace();
                break;
        }
        PersistProfileSnapshot();               // 浮动条任何改动立即同步进当前学科方案文件
        Invalidate();
    }

    private bool IsBarOn(BarKind kind, bool left)
    {
        var st = _host.State;
        return kind switch
        {
            BarKind.Side => left ? st.Bars.LeftOn : st.Bars.RightOn,
            BarKind.Page => st.PageBarEnabled, BarKind.Zoom => st.ZoomBarEnabled, _ => st.Bars.MainOn,
        };
    }

    /// <summary>批注栏恢复默认：横放、回屏幕底部正中。</summary>
    private void ResetToolbarMainPlace()
    {
        var main = ReadToolbarSurface("mainBar");
        WriteToolbarMainTemplate(false);
        WriteToolbarMainPlacement(ToolbarSettingsLayout.ForPosition(main?.Placement, vertical: false, 0));
        CommitToolbarSettingsChange(anchorOrDirectionChanged: true);
    }

    /// <summary>两个开关一起写：缩放条的键存的是"和翻页条不一样时才写"，不能只写一个。</summary>
    private void SetBarSwitches(bool pageOn, bool zoomOn)
    {
        _host?.Commands.SetPageBarEnabled(pageOn);
        _host?.Commands.SetZoomBarEnabled(zoomOn);
        var p = EnsureToolbarProfileSnapshot();
        if (pageOn) p.Preferences.Remove(UiProfilePreferences.KeyPageBarEnabled);
        else p.Preferences[UiProfilePreferences.KeyPageBarEnabled] = "0";
        var zoom = UiProfilePreferences.StoreZoomBar(pageOn, zoomOn);
        if (zoom == null) p.Preferences.Remove(UiProfilePreferences.KeyZoomBarEnabled);
        else p.Preferences[UiProfilePreferences.KeyZoomBarEnabled] = zoom;
    }

    private void ActivateToolbarRadialLabels()
    {
        bool next = !_host.State.RadialLabelsOn;
        _host.Commands.SetRadialLabels(next);
        var p = EnsureToolbarProfileSnapshot();
        if (next) p.Preferences[UiProfilePreferences.KeyRadialLabels] = "1";
        else p.Preferences.Remove(UiProfilePreferences.KeyRadialLabels);
        CommitToolbarSettingsChange();
        SyncRadialPreview();
    }

    private void ActivateToolbarAssistiveDot()
    {
        bool next = !_host.State.AssistiveDotOn;
        _host.Commands.SetAssistiveDot(next);
        var p = EnsureToolbarProfileSnapshot();
        if (next) p.Preferences[UiProfilePreferences.KeyAssistiveDot] = "1";
        else p.Preferences.Remove(UiProfilePreferences.KeyAssistiveDot);
        SavePrefs();
        _toolbarUi.Invalidate();
        Invalidate();
        SyncRadialPreview();
    }

    /// <summary>「呼出盘」总开关：小白点 / 快捷键 / 两指手势三个入口一处关（2026-12-20 用户："直接加一个关闭开启圆盘"）。</summary>
    private void ActivateToolbarRadialMaster()
    {
        bool next = !_host.State.RadialPaletteOn;
        _host.Commands.SetRadialPaletteEnabled(next);
        var p = EnsureToolbarProfileSnapshot();
        // 默认开：开 = 删项，关才写 "0"（小白点自己的 ui.assistiveDot 不动，重新打开时它还在）。
        if (next) p.Preferences.Remove(UiProfilePreferences.KeyRadialPalette);
        else p.Preferences[UiProfilePreferences.KeyRadialPalette] = "0";
        SavePrefs();
        _toolbarUi.Invalidate();
        Invalidate();
        SyncRadialPreview();
    }

    private void ResetToolbarRadialSectors()
    {
        _host.Commands.ResetRadialSectors();
        var p = EnsureToolbarProfileSnapshot();
        p.Preferences.Remove(UiProfilePreferences.KeyRadialSectors);
        SavePrefs();
        _toolbarUi.Invalidate();
        Invalidate();
        SyncRadialPreview();
    }

    private void SelectToolbarRadialSlot(int index)
    {
        if (index < 0 || index >= RadialCatalog.SectorCount) return;
        if (_toolbarUi.RadialSelectedSlot == index) return;
        _toolbarUi.RadialSelectedSlot = index;
        _toolbarUi.Invalidate();
        Invalidate();
        SyncRadialPreview();
    }

    private void AssignToolbarRadialCandidate(int candidateIndex)
    {
        if (_host == null) return;
        if (candidateIndex < 0 || candidateIndex >= RadialCatalog.Candidates.Length) return;
        int slot = Math.Clamp(_toolbarUi.RadialSelectedSlot, 0, RadialCatalog.SectorCount - 1);
        string id = RadialCatalog.Candidates[candidateIndex].Id;
        var secs = RadialCatalog.ParseSectors(_host.State.RadialSectorsRaw);
        _host.Commands.SetRadialSector(slot, id);
        secs[slot] = id;
        string raw = RadialCatalog.SerializeSectors(secs);
        var p = EnsureToolbarProfileSnapshot();
        if (raw == null) p.Preferences.Remove(UiProfilePreferences.KeyRadialSectors);
        else p.Preferences[UiProfilePreferences.KeyRadialSectors] = raw;
        SavePrefs();
        _toolbarUi.Invalidate();
        Invalidate();
        SyncRadialPreview();
    }

    private bool CanDragToolbarChip(int cell)
    {
        if (cell <= 0 || cell >= ToolbarSettingsLayout.TotalChipSlotCount
            || ToolbarSettingsLayout.IsLockedCell(cell) || !CanDragChip(cell)) return false;
        var g = EnsureToolbarSettingsGeometry();
        return g.Groups.TryZoneOf(cell, out _);      // 主栏 / 二级栏 / 未显示三区都可拖
    }

    private int ToolbarChipAt(float x, float y)
    {
        if (_settingsCat != SettingsCategory.Toolbar || _toolbarUi.SubTab != 0) return -1;
        var g = EnsureToolbarSettingsGeometry();
        for (int cell = 1; cell < ToolbarSettingsLayout.TotalChipSlotCount; cell++)
        {
            if (!g.HasChip[cell]) continue;
            if (g.Chips[cell].Contains(x, y)) return cell;
        }
        return -1;
    }

    private int ToolbarControlHitAt(float x, float y)
    {
        if (_settingsCat == SettingsCategory.Toolbar)
        {
            if (ToolbarSubTabRect(0).Contains(x, y)) return MoreHitToolbarSubTab0;
            if (ToolbarSubTabRect(1).Contains(x, y)) return MoreHitToolbarSubTab1;
            if (_toolbarUi.SubTab == 1)
            {
                var bars = EnsureBarsGeometry();
                if (BarsSettingsLayout.LockHitAt(bars, x, y)) return MoreHitBarsLock;
                int part = BarsSettingsLayout.HitAt(bars, x, y);
                return part >= 0 ? MoreHitBars + part : MoreHitNone;
            }
            var g = EnsureToolbarSettingsGeometry();
            for (int i = 0; i < 3; i++)
                if (!g.Profiles[i].IsEmpty && g.Profiles[i].Contains(x, y))
                    return MoreHitProfile + i;
            if (g.ControlRows[0].Contains(x, y)) return MoreHitToolbarLabels;
            if (g.ControlRows[1].Contains(x, y)) return MoreHitToolbarSecondary;
            if (g.ActiveLayoutPreset >= 0 && !g.LayoutPresetReset.IsEmpty
                && g.LayoutPresetReset.Contains(x, y))
                return MoreHitToolbarPresetReset;
            for (int i = 0; i < g.LayoutPresets.Length; i++)
                if (!g.LayoutPresets[i].IsEmpty && g.LayoutPresets[i].Contains(x, y))
                    return MoreHitToolbarLayoutPreset + i;
            return MoreHitNone;
        }
        if (_settingsCat == SettingsCategory.QuickRadial)
        {
            var q = EnsureQuickRadialGeometry();
            if (!q.MasterRow.IsEmpty && q.MasterRow.Contains(x, y)) return MoreHitToolbarRadialMaster;
            // 总开关关着时小白点那一行只是展示（变灰）：不给命中，免得点出一个"看不见的小白点"开关。
            if (q.RadialPaletteOn && !q.DotRow.IsEmpty && q.DotRow.Contains(x, y)) return MoreHitToolbarAssistiveDot;
            if (!q.LabelsRow.IsEmpty && q.LabelsRow.Contains(x, y)) return MoreHitToolbarRadialLabels;
            if (!q.ResetLink.IsEmpty && q.ResetLink.Contains(x, y)) return MoreHitToolbarRadialReset;
            for (int i = 0; i < q.SectorButtons.Length; i++)
                if (!q.SectorButtons[i].IsEmpty && q.SectorButtons[i].Contains(x, y))
                    return MoreHitToolbarRadialSector + i;
            for (int i = 0; i < q.PoolButtons.Length; i++)
                if (!q.PoolButtons[i].IsEmpty && q.PoolButtons[i].Contains(x, y))
                    return MoreHitToolbarRadialPool + i;
            return MoreHitNone;
        }
        return MoreHitNone;
    }

    private Color4 ToolbarAccentText => _dark ? new Color4(0.43f, 0.72f, 1f, 1f) : Tokens.Accent;

    private Color4 ToolbarSoftFill(bool hovered)
        => _dark ? new Color4(1f, 1f, 1f, hovered ? 0.11f : 0.06f)
                 : new Color4(0f, 0f, 0f, hovered ? 0.075f : 0.045f);

    private Color4 ToolbarChipFill(ToolbarSettingsZone zone, bool hovered)
    {
        if (zone == ToolbarSettingsZone.Hidden)
            return _dark ? new Color4(1f, 1f, 1f, hovered ? 0.065f : 0.025f)
                         : new Color4(0f, 0f, 0f, hovered ? 0.05f : 0.018f);
        if (zone == ToolbarSettingsZone.Secondary)
            return _dark ? new Color4(0.43f, 0.72f, 1f, hovered ? 0.14f : 0.065f)
                         : new Color4(0f, 0.404f, 0.753f, hovered ? 0.11f : 0.05f);
        return _dark ? new Color4(1f, 1f, 1f, hovered ? 0.13f : 0.075f)
                     : new Color4(1f, 1f, 1f, hovered ? 0.98f : 0.84f);
    }

    // ---- 统一分组卡片视觉（浅色 / 深色双适配，2026-12-29 方案 B）------------
    private Color4 SettingsCardFill => _dark
        ? new Color4(1f, 1f, 1f, 0.045f)
        : new Color4(0f, 0f, 0f, 0.028f);

    private Color4 SettingsCardBorder => _dark
        ? new Color4(1f, 1f, 1f, 0.08f)
        : new Color4(0f, 0f, 0f, 0.06f);

    private void DrawSettingsCard(ID2D1DeviceContext ctx, RectF card)
    {
        if (card.IsEmpty) return;
        if (card.MaxY < SettingsViewportTop() - 8f || card.MinY > SettingsViewportBottom() + 8f) return;
        var rr = new RoundedRectangle(
            new Vortice.RawRectF(card.MinX, card.MinY, card.MaxX, card.MaxY), 10f, 10f);
        ctx.FillRoundedRectangle(rr, Brush(ctx, SettingsCardFill));
        ctx.DrawRoundedRectangle(rr, Brush(ctx, SettingsCardBorder), 1f);
    }

    private void DrawSettingsGroupTitle(ID2D1DeviceContext ctx, RectF r, string title)
    {
        if (r.IsEmpty || r.MaxY <= SettingsViewportTop() || r.MinY >= SettingsViewportBottom()) return;
        _widgets.TextLeftMiddle(ctx, title,
            new RectF { MinX = r.MinX + 2f, MinY = r.MinY, MaxX = r.MaxX - 4f, MaxY = r.MaxY },
            12f, Brush(ctx, MutedCol));
    }

    private void DrawSettingsRowDivider(ID2D1DeviceContext ctx, in RectF card, float y)
    {
        if (y <= SettingsViewportTop() - 1f || y >= SettingsViewportBottom() + 1f) return;
        ctx.DrawLine(
            new Vector2(card.MinX + SettingsCardPadX, y),
            new Vector2(card.MaxX - SettingsCardPadX, y),
            Brush(ctx, SettingsCardBorder), 1f);
    }

    /// <summary>画一组标准设置行卡片（组标题在卡片正上方、卡片内 12px 左右内边距、行间细分割线）。</summary>
    private void DrawSettingsRowGroups(ID2D1DeviceContext ctx, float groupsTopContent,
        SettingsRowGroupSpec[] groups)
    {
        float left = SettingsContentLeft();
        float width = SettingsContentW();
        float y = groupsTopContent;
        for (int gi = 0; gi < groups.Length; gi++)
        {
            var g = groups[gi];
            DrawSettingsGroupTitle(ctx, new RectF
            {
                MinX = left, MinY = SettingsY(y),
                MaxX = left + width, MaxY = SettingsY(y) + SettingsGroupHeadH,
            }, g.Title);
            y += SettingsGroupHeadH;
            float cardH = SettingsCardHeight(g.Rows.Length);
            float cardTopContent = y;
            var card = new RectF
            {
                MinX = left, MinY = SettingsY(cardTopContent),
                MaxX = left + width, MaxY = SettingsY(cardTopContent) + cardH,
            };
            DrawSettingsCard(ctx, card);
            for (int k = 0; k < g.Rows.Length; k++)
            {
                float rowTop = SettingsY(cardTopContent + SettingsCardPadY + k * MoreRowH);
                if (k > 0) DrawSettingsRowDivider(ctx, card, rowTop);
                int rowIdx = RowIndex(g.Rows[k]);
                if (rowIdx >= 0) DrawMoreRow(ctx, rowIdx);
            }
            y = cardTopContent + cardH;
            if (gi < groups.Length - 1) y += SettingsGroupGap;
        }
    }

    private void DrawToolbarSettingsSection(ID2D1DeviceContext ctx)
    {
        var g = EnsureToolbarSettingsGeometry();
        DrawToolbarLayoutPresetCard(ctx, g);
        DrawToolbarControls(ctx, g);
        DrawToolbarHint(ctx, g);
        DrawToolbarZoneCards(ctx, g);
        DrawToolbarDragGhost(ctx, g);
    }

    private void DrawToolbarLayoutPresetCard(ID2D1DeviceContext ctx, ToolbarSettingsGeometry g)
    {
        var card = RectFromUi(g.LayoutPresetCard);
        if (card.IsEmpty) return;
        DrawToolbarSoftCard(ctx, card);
        _widgets.TextLeftMiddle(ctx, "教学方案", RectFromUi(g.LayoutPresetTitle), 12f, Brush(ctx, InkCol));
        var reset = RectFromUi(g.LayoutPresetReset);
        if (!reset.IsEmpty && g.ActiveLayoutPreset >= 0)
        {
            const string resetText = "恢复本方案默认";
            float tw = _widgets.Measure(resetText, 11f);
            var box = new RectF
            {
                MinX = MathF.Max(reset.MinX, reset.MaxX - tw), MinY = reset.MinY,
                MaxX = reset.MaxX, MaxY = reset.MaxY,
            };
            bool hot = _moreHover == MoreHitToolbarPresetReset;
            if (hot)
                ctx.FillRoundedRectangle(
                    new RoundedRectangle(new Vortice.RawRectF(box.MinX - 4f, box.MinY + 1f,
                        box.MaxX + 4f, box.MaxY - 1f), 6f, 6f),
                    Brush(ctx, HoverCol));
            _widgets.TextLeftMiddle(ctx, resetText, box, 11f,
                Brush(ctx, hot ? ToolbarAccentText : MutedCol));
        }
        for (int i = 0; i < ToolbarSettingsLayout.LayoutPresets.Length && i < g.LayoutPresets.Length; i++)
        {
            var b = RectFromUi(g.LayoutPresets[i]);
            if (b.IsEmpty) continue;
            bool active = g.ActiveLayoutPreset == i;
            bool hot = _moreHover == MoreHitToolbarLayoutPreset + i;
            var rr = new RoundedRectangle(new Vortice.RawRectF(b.MinX, b.MinY, b.MaxX, b.MaxY), 8f, 8f);
            if (active) ctx.FillRoundedRectangle(rr, Brush(ctx, Tokens.Accent));
            else ctx.FillRoundedRectangle(rr, Brush(ctx, ToolbarSoftFill(hot)));
            Color4 border = active ? Tokens.Accent : hot ? ToolbarAccentText : BorderCol;
            float alpha = active ? 0.9f : hot ? 0.85f : (_dark ? 0.50f : 0.34f);
            ctx.DrawRoundedRectangle(rr, Brush(ctx, new Color4(border.R, border.G, border.B, alpha)),
                active || hot ? 1.5f : 1f);
            _widgets.Text(ctx, ToolbarSettingsLayout.LayoutPresets[i].Name, b, 12f,
                Brush(ctx, active ? Tokens.AccentInk : InkCol));
        }
    }

    private void DrawToolbarSoftCard(ID2D1DeviceContext ctx, RectF card)
        => DrawSettingsCard(ctx, card);

    /// <summary>与 DrawSegmentPair 同款浅灰圆角轨道 + 白色浮起选中胶囊 + 蓝色高亮文字；3 档：精简 / 自定义 / 全部。</summary>
    private void DrawToolbarProfileTrack(ID2D1DeviceContext ctx, ToolbarSettingsGeometry g)
    {
        var track = RectFromUi(g.ProfileTrack);
        if (!track.IsEmpty)
        {
            var tr = new RoundedRectangle(new Vortice.RawRectF(track.MinX, track.MinY, track.MaxX, track.MaxY), 9f, 9f);
            ctx.FillRoundedRectangle(tr, Brush(ctx, _dark ? new Color4(1f, 1f, 1f, 0.06f) : new Color4(0f, 0f, 0f, 0.045f)));
            ctx.DrawRoundedRectangle(tr, Brush(ctx, new Color4(BorderCol.R, BorderCol.G, BorderCol.B, 0.55f)), 1f);
        }
        for (int i = 0; i < 3 && i < g.Profiles.Length; i++)
        {
            var r = RectFromUi(g.Profiles[i]);
            if (r.IsEmpty) continue;
            bool active = ProfileIndex() == i;
            bool hot = _moreHover == MoreHitProfile + i;
            var rr = new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 7f, 7f);
            if (active)
                ctx.FillRoundedRectangle(rr, Brush(ctx, _dark ? new Color4(1f, 1f, 1f, 0.14f)
                                                               : new Color4(1f, 1f, 1f, 0.95f)));
            else if (hot) ctx.FillRoundedRectangle(rr, Brush(ctx, HoverCol));
            if (active)
                ctx.DrawRoundedRectangle(rr, Brush(ctx, new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, 0.38f)), 1f);
            _widgets.Text(ctx, ProfileName(i), r, 12f, Brush(ctx, active ? ToolbarAccentText : InkCol));
        }
    }

    private void DrawToolbarControls(ID2D1DeviceContext ctx, ToolbarSettingsGeometry g)
    {
        DrawToolbarSoftCard(ctx, RectFromUi(g.ControlCard));
        _widgets.TextLeftMiddle(ctx, "按钮数量", RectFromUi(g.ProfileLabel), 12.5f, Brush(ctx, InkCol));
        DrawToolbarProfileTrack(ctx, g);
        for (int row = 0; row < g.ControlRows.Length; row++)
        {
            var r = RectFromUi(g.ControlRows[row]);
            if (_moreHover == (row == 0 ? MoreHitToolbarLabels : MoreHitToolbarSecondary))
                ctx.FillRoundedRectangle(
                    new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 8f, 8f),
                    Brush(ctx, HoverCol));
            var sw = RectFromUi(g.ControlSwitches[row]);
            _widgets.TextLeftMiddle(ctx, ToolbarControlTitles[row],
                new RectF { MinX = r.MinX, MinY = r.MinY, MaxX = sw.MinX - 10f, MaxY = r.MaxY },
                12.5f, Brush(ctx, InkCol));
            DrawSwitch(ctx, sw, row == 0 ? g.ShowLabels : g.SecondaryEnabled);
        }
    }

    /// <summary>两选一的分段按钮（横放 / 竖放）。</summary>
    private void DrawSegmentPair(ID2D1DeviceContext ctx, in UiRect trackUi, in UiRect first, in UiRect second,
        string[] labels, int activeIndex, int hitBase)
    {
        var track = RectFromUi(trackUi);
        if (track.IsEmpty) return;
        var tr = new RoundedRectangle(new Vortice.RawRectF(track.MinX, track.MinY, track.MaxX, track.MaxY), 9f, 9f);
        ctx.FillRoundedRectangle(tr, Brush(ctx, _dark ? new Color4(1f, 1f, 1f, 0.06f) : new Color4(0f, 0f, 0f, 0.045f)));
        ctx.DrawRoundedRectangle(tr, Brush(ctx, new Color4(BorderCol.R, BorderCol.G, BorderCol.B, 0.55f)), 1f);
        for (int i = 0; i < 2 && i < labels.Length; i++)
        {
            var b = RectFromUi(i == 0 ? first : second);
            if (b.IsEmpty) continue;
            bool active = i == activeIndex;
            bool hot = _moreHover == hitBase + i;
            var br = new RoundedRectangle(new Vortice.RawRectF(b.MinX, b.MinY, b.MaxX, b.MaxY), 7f, 7f);
            if (active)
                ctx.FillRoundedRectangle(br, Brush(ctx, _dark ? new Color4(1f, 1f, 1f, 0.14f)
                                                               : new Color4(1f, 1f, 1f, 0.95f)));
            else if (hot) ctx.FillRoundedRectangle(br, Brush(ctx, HoverCol));
            if (active)
                ctx.DrawRoundedRectangle(br, Brush(ctx, new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, 0.38f)), 1f);
            _widgets.Text(ctx, labels[i], b, 12f, Brush(ctx, active ? ToolbarAccentText : InkCol));
        }
    }

    private void DrawToolbarHint(ID2D1DeviceContext ctx, ToolbarSettingsGeometry g)
    {
        string text = g.SecondaryEnabled
            ? "点击按钮在「主栏 → 二级栏 → 未显示」间移动 · 拖动主栏按钮/分割线可调整顺序"
            : "点击按钮或分割线在「主栏 / 未显示」间切换 · 拖动可调整顺序";
        _widgets.TextLeftMiddle(ctx, text, RectFromUi(g.Hint), 11.5f, Brush(ctx, MutedCol));
    }

    private void DrawToolbarZoneCards(ID2D1DeviceContext ctx, ToolbarSettingsGeometry g)
    {
        var st = _host.State;
        for (int z = 0; z < 3; z++)
        {
            var zone = (ToolbarSettingsZone)z;
            if (zone == ToolbarSettingsZone.Secondary && !g.SecondaryEnabled) continue;
            var card = RectFromUi(g.Cards[z]);
            if (card.IsEmpty) continue;
            DrawToolbarZoneCard(ctx, g, zone, card, st);
        }
    }

    private void DrawToolbarZoneCard(ID2D1DeviceContext ctx, ToolbarSettingsGeometry g,
        ToolbarSettingsZone zone, RectF card, in UiState st)
    {
        bool hidden = zone == ToolbarSettingsZone.Hidden;
        DrawSettingsCard(ctx, card);
        var list = g.Groups.Cells(zone);
        string title = zone switch
        {
            ToolbarSettingsZone.Main => $"主栏按钮 · {list.Count}",
            ToolbarSettingsZone.Secondary => $"二级栏按钮 · {list.Count}",
            _ => $"未显示 · {list.Count}",
        };
        _widgets.TextLeftMiddle(ctx, title,
            new RectF { MinX = card.MinX + 12f, MinY = card.MinY + 10f, MaxX = card.MaxX - 12f, MaxY = card.MinY + 28f },
            12f, Brush(ctx, hidden ? MutedCol : InkCol));
        if (list.Count == 0)
        {
            string msg = zone == ToolbarSettingsZone.Secondary
                ? "当前为空，点击下方或上方按钮即可收进二级栏"
                : "所有工具均已显示";
            var box = new RectF
            {
                MinX = card.MinX + 12f,
                MinY = card.MinY + 38f,
                MaxX = card.MaxX - 12f,
                MaxY = card.MaxY - 8f,
            };
            _widgets.TextLeftMiddle(ctx, msg, box, 11.5f, Brush(ctx, MutedCol));
            return;
        }
        foreach (int cell in list)
        {
            if (!g.HasChip[cell]) continue;
            DrawToolbarChip(ctx, g, cell, zone, RectFromUi(g.Chips[cell]), st);
        }
    }

    private void DrawToolbarChip(ID2D1DeviceContext ctx, ToolbarSettingsGeometry g, int cell,
        ToolbarSettingsZone zone, RectF chip, in UiState st)
    {
        if (chip.IsEmpty) return;
        bool hot = _moreHover == MoreHitChip + cell;
        bool dropTarget = _order.Dragging && _order.Drop == cell;
        bool locked = ToolbarSettingsLayout.IsLockedCell(cell);
        bool divider = ToolbarSettingsLayout.IsDividerCell(cell);
        var rr = new RoundedRectangle(new Vortice.RawRectF(chip.MinX, chip.MinY, chip.MaxX, chip.MaxY), 8f, 8f);
        Color4 fill = ToolbarChipFill(zone, hot);
        if (divider && zone == ToolbarSettingsZone.Main && !hot && !dropTarget)
            fill = new Color4(fill.R, fill.G, fill.B, fill.A * 0.58f);
        ctx.FillRoundedRectangle(rr, Brush(ctx, fill));
        Color4 border = dropTarget ? Tokens.Accent : hot ? ToolbarAccentText
            : divider ? new Color4(BorderCol.R, BorderCol.G, BorderCol.B, BorderCol.A * 0.78f) : BorderCol;
        float borderAlpha = hot || dropTarget ? 0.85f
            : divider ? (_dark ? 0.38f : 0.25f) : (_dark ? 0.50f : 0.34f);
        ctx.DrawRoundedRectangle(rr, Brush(ctx, new Color4(border.R, border.G, border.B,
            borderAlpha)), hot || dropTarget ? 1.5f : 1f);
        float midY = (chip.MinY + chip.MaxY) * 0.5f;
        var iconBox = new RectF
        {
            MinX = chip.MinX + 8f, MinY = midY - 8f, MaxX = chip.MinX + 24f, MaxY = midY + 8f,
        };
        Color4 ink = zone == ToolbarSettingsZone.Hidden
            ? new Color4(MutedCol.R, MutedCol.G, MutedCol.B, 0.90f)
            : InkCol;
        DrawCellIcon(ctx, cell, iconBox, 16f, ink, false, st);
        string label = CellLabel(cell);
        float rightPad = locked ? 16f : 6f;
        var textBox = new RectF
        {
            MinX = chip.MinX + 28f, MinY = chip.MinY, MaxX = chip.MaxX - rightPad, MaxY = chip.MaxY,
        };
        _widgets.TextLeftMiddle(ctx, label, textBox, 12f,
            Brush(ctx, zone == ToolbarSettingsZone.Hidden ? MutedCol : InkCol));
        if (locked)
        {
            var dot = new Vector2(chip.MaxX - 8f, midY);
            ctx.FillEllipse(new Ellipse(dot, 2f, 2f),
                Brush(ctx, new Color4(InkCol.R, InkCol.G, InkCol.B, 0.26f)));
        }
    }

    private void ToggleBarsLock()
    {
        if (_host == null) return;
        _host.Commands.SetBarsLockedInClass(!_host.State.Bars.LockedInClass);
        PersistProfileSnapshot();
        Invalidate();
    }

    private string CurrentSubjectSchemeName()
    {
        string id = _profileSnapshot?.Id ?? "";
        if (string.IsNullOrEmpty(id)) return Loc.Tr(UiProfileTemplates.SubjectNames[0]);
        int slot = UiProfileTemplates.SubjectSlotIndex(id);
        if (slot >= 0) return Loc.Tr(UiProfileTemplates.SubjectNames[slot]);
        return string.IsNullOrWhiteSpace(_profileSnapshot?.Name) ? Loc.Tr("自定义") : Loc.Tr(_profileSnapshot.Name);
    }

    private void DrawBarsSection(ID2D1DeviceContext ctx)
    {
        var g = EnsureBarsGeometry();
        bool locked = _host != null && _host.State.Bars.LockedInClass;
        _widgets.TextLeftMiddle(ctx, "上课时锁定条位置", RectFromUi(g.LockLabel), 13f, Brush(ctx, InkCol));
        DrawSwitch(ctx, RectFromUi(g.LockSwitch), locked);
        var hintBox = RectFromUi(g.Hint);
        if (g.Hint.MaxY <= SettingsViewportTop() - 1f || g.Hint.MinY >= SettingsViewportBottom() + 1f)
        {
            /* 滚出视口不画 */
        }
        else
        {
            string hint = Loc.T(
                "当前方案：{0} · 本页可拖条挪位置、拖圆点或滚轮改大小；不透明度仅调背景框（待机整体变淡在「课件与白板」开关）",
                CurrentSubjectSchemeName());
            _widgets.Text(ctx, hint, hintBox, 11f, Brush(ctx, MutedCol), center: false);
        }
        foreach (var kind in BarsSettingsLayout.Order) DrawBarCard(ctx, kind, g.Cards[(int)kind]);
    }

    private void DrawBarCard(ID2D1DeviceContext ctx, BarKind kind, BarCardGeometry c)
    {
        DrawSettingsCard(ctx, RectFromUi(c.Card));
        if (_host == null) return;
        int hitBase = MoreHitBars + (int)kind * BarsSettingsLayout.CodesPerBar;
        var bars = _host.State.Bars;
        var look = bars.Of(kind);
        _widgets.TextLeftMiddle(ctx, BarsSettingsLayout.Title(kind), RectFromUi(c.Title), 13f, Brush(ctx, InkCol));
        if (!c.Note.IsEmpty)
            _widgets.TextLeftMiddle(ctx, BarsSettingsLayout.Note(kind), RectFromUi(c.Note), 11f, Brush(ctx, MutedCol));
        if (kind == BarKind.Side)
        {
            _widgets.Text(ctx, "左", RectFromUi(c.SwitchLabels[0]), 12f, Brush(ctx, InkCol));
            _widgets.Text(ctx, "右", RectFromUi(c.SwitchLabels[1]), 12f, Brush(ctx, InkCol));
            DrawSwitch(ctx, RectFromUi(c[BarPart.Switch2]), bars.RightOn);
        }
        DrawSwitch(ctx, RectFromUi(c[BarPart.Switch]), IsBarOn(kind, left: true));

        _widgets.TextLeftMiddle(ctx, "大小", RectFromUi(c.ScaleLabel), 12f, Brush(ctx, InkCol));
        _widgets.Text(ctx, Percent(look.Scale), RectFromUi(c.ScaleValue), 12f, Brush(ctx, InkCol));
        _widgets.TextLeftMiddle(ctx, "不透明度", RectFromUi(c.OpacityLabel), 12f, Brush(ctx, InkCol));
        _widgets.Text(ctx, Percent(look.Opacity), RectFromUi(c.OpacityValue), 12f, Brush(ctx, InkCol));
        DrawBarButton(ctx, c, BarPart.Smaller, "－", hitBase, look.Scale > BarSetup.MinScale + 0.001f);
        float max = kind == BarKind.Main ? BarScaleCap() : BarSetup.MaxScale;
        DrawBarButton(ctx, c, BarPart.Bigger, "＋", hitBase, look.Scale < max - 0.001f);
        DrawBarButton(ctx, c, BarPart.Fainter, "－", hitBase, look.Opacity > 0.001f);
        DrawBarButton(ctx, c, BarPart.Solider, "＋", hitBase, look.Opacity < 0.999f);
        DrawBarButton(ctx, c, BarPart.Reset, "恢复默认", hitBase, true);
        if (kind == BarKind.Side) return;
        bool vertical = kind switch
        {
            BarKind.Page => bars.PageVertical, BarKind.Zoom => bars.ZoomVertical,
            _ => UiLayoutSolver.IsVerticalMainBar(ReadToolbarSurface("mainBar")),
        };
        DrawSegmentPair(ctx, c.DirTrack, c[BarPart.Horizontal], c[BarPart.Vertical],
            BarsSettingsLayout.DirectionLabels, vertical ? 1 : 0, hitBase + (int)BarPart.Horizontal);

        static string Percent(float v) => $"{(int)MathF.Round(v * 100f)}%";
    }

    private void DrawBarButton(ID2D1DeviceContext ctx, BarCardGeometry c, BarPart part, string text, int hitBase, bool enabled)
    {
        var b = RectFromUi(c[part]);
        bool hot = enabled && _moreHover == hitBase + (int)part;
        var rr = new RoundedRectangle(new Vortice.RawRectF(b.MinX, b.MinY, b.MaxX, b.MaxY), 7f, 7f);
        ctx.FillRoundedRectangle(rr, Brush(ctx, ToolbarSoftFill(hot)));
        ctx.DrawRoundedRectangle(rr, Brush(ctx, new Color4(BorderCol.R, BorderCol.G, BorderCol.B, _dark ? 0.50f : 0.34f)), 1f);
        _widgets.Text(ctx, text, b, 12f, Brush(ctx, !enabled ? MutedCol : hot ? ToolbarAccentText : InkCol));
    }

    private void DrawQuickRadialSettingsSection(ID2D1DeviceContext ctx)
    {
        var g = EnsureQuickRadialGeometry();
        DrawQuickRadialDotCard(ctx, g);
        DrawQuickRadialSectorsCard(ctx, g);
        DrawQuickRadialPoolCard(ctx, g);
    }

    private void DrawQuickRadialDotCard(ID2D1DeviceContext ctx, QuickRadialSettingsGeometry g)
    {
        DrawToolbarSoftCard(ctx, RectFromUi(g.DotCard));
        // 第一行：「呼出盘」总开关（2026-12-20）。关掉后小白点隐藏、快捷键和两指手势都不呼出。
        var master = RectFromUi(g.MasterRow);
        if (!master.IsEmpty)
        {
            if (_moreHover == MoreHitToolbarRadialMaster)
                ctx.FillRoundedRectangle(
                    new RoundedRectangle(new Vortice.RawRectF(master.MinX, master.MinY, master.MaxX, master.MaxY), 8f, 8f),
                    Brush(ctx, HoverCol));
            var msw = RectFromUi(g.MasterSwitch);
            float mTextRight = msw.IsEmpty ? master.MaxX - 8f : msw.MinX - 10f;
            _widgets.TextLeftMiddle(ctx, "呼出盘（圆盘快捷菜单）",
                new RectF { MinX = master.MinX, MinY = master.MinY, MaxX = mTextRight, MaxY = master.MaxY },
                12.5f, Brush(ctx, InkCol));
            DrawSwitch(ctx, msw, g.RadialPaletteOn);
        }

        var row = RectFromUi(g.DotRow);
        if (row.IsEmpty) return;
        // 总开关关着时这一行只是展示：不给悬停、字变灰、开关画成关（命中那边同样不给）。
        bool dotInteractive = g.RadialPaletteOn;
        if (dotInteractive && _moreHover == MoreHitToolbarAssistiveDot)
            ctx.FillRoundedRectangle(
                new RoundedRectangle(new Vortice.RawRectF(row.MinX + 4f, row.MinY + 1f,
                    row.MaxX - 4f, row.MaxY - 1f), 8f, 8f),
                Brush(ctx, HoverCol));
        var sw = RectFromUi(g.DotSwitch);
        float textRight = sw.IsEmpty ? row.MaxX - 8f : sw.MinX - 10f;
        _widgets.TextLeftMiddle(ctx, "悬浮呼出圆点（小白点）",
            new RectF { MinX = row.MinX, MinY = row.MinY, MaxX = textRight, MaxY = row.MaxY },
            12.5f, Brush(ctx, dotInteractive ? InkCol : MutedCol));
        DrawSwitch(ctx, sw, dotInteractive && g.AssistiveDotOn);

        var labelsRow = RectFromUi(g.LabelsRow);
        if (!labelsRow.IsEmpty)
        {
            if (_moreHover == MoreHitToolbarRadialLabels)
                ctx.FillRoundedRectangle(
                    new RoundedRectangle(new Vortice.RawRectF(labelsRow.MinX, labelsRow.MinY,
                        labelsRow.MaxX, labelsRow.MaxY), 8f, 8f),
                    Brush(ctx, HoverCol));
            var lsw = RectFromUi(g.LabelsSwitch);
            float lTextRight = lsw.IsEmpty ? labelsRow.MaxX - 8f : lsw.MinX - 10f;
            float titleW = MathF.Min(108f, MathF.Max(1f, lTextRight - labelsRow.MinX));
            _widgets.TextLeftMiddle(ctx, "呼出盘显示文字",
                new RectF { MinX = labelsRow.MinX, MinY = labelsRow.MinY,
                    MaxX = labelsRow.MinX + titleW, MaxY = labelsRow.MaxY },
                12.5f, Brush(ctx, InkCol));
            float subLeft = labelsRow.MinX + titleW + 6f;
            if (lTextRight - subLeft > 20f)
                _widgets.TextLeftMiddle(ctx, "关闭时仅显示图标，圆心提示名称",
                    new RectF { MinX = subLeft, MinY = labelsRow.MinY, MaxX = lTextRight, MaxY = labelsRow.MaxY },
                    11f, Brush(ctx, MutedCol));
            DrawSwitch(ctx, lsw, g.RadialLabelsOn);
        }

        var hint = RectFromUi(g.DotHint);
        string hintText = !g.RadialPaletteOn
            ? "呼出盘已关闭：小白点隐藏，快捷键和两指手势都不再呼出；下面的扇区设置会保留"
            : g.AssistiveDotOn
            ? "单击小白点呼出圆盘（穿透 PPT 可用），全屏任意拖动；也可两指轻点/长按或按 Ctrl+Alt+Shift+Q 呼出"
            : "已隐藏小白点；仍可通过两指轻点/长按或按 Ctrl+Alt+Shift+Q 呼出快捷圆盘";
        _widgets.Text(ctx, hintText, hint, 11.5f, Brush(ctx, MutedCol), center: false);
    }

    private void DrawQuickRadialSectorsCard(ID2D1DeviceContext ctx, QuickRadialSettingsGeometry g)
    {
        DrawToolbarSoftCard(ctx, RectFromUi(g.SectorsCard));
        _widgets.TextLeftMiddle(ctx, "呼出盘 8 扇区 · 点选要替换的方向",
            RectFromUi(g.SectorsTitle), 12f, Brush(ctx, InkCol));
        var reset = RectFromUi(g.ResetLink);
        if (!reset.IsEmpty)
        {
            bool hot = _moreHover == MoreHitToolbarRadialReset;
            if (hot)
                ctx.FillRoundedRectangle(
                    new RoundedRectangle(new Vortice.RawRectF(reset.MinX, reset.MinY,
                        reset.MaxX, reset.MaxY), 6f, 6f),
                    Brush(ctx, HoverCol));
            Color4 linkColor = g.IsDefault
                ? new Color4(MutedCol.R, MutedCol.G, MutedCol.B, 0.72f)
                : ToolbarAccentText;
            _widgets.Text(ctx, "恢复默认", reset, 11.5f, Brush(ctx, linkColor));
        }
        for (int i = 0; i < RadialCatalog.SectorCount && i < g.SectorButtons.Length; i++)
        {
            var chip = RectFromUi(g.SectorButtons[i]);
            if (chip.IsEmpty) continue;
            bool selected = i == g.SelectedSlot;
            bool hot = _moreHover == MoreHitToolbarRadialSector + i;
            var cr = new RoundedRectangle(new Vortice.RawRectF(chip.MinX, chip.MinY, chip.MaxX, chip.MaxY), 8f, 8f);
            if (selected)
                ctx.FillRoundedRectangle(cr, Brush(ctx, new Color4(
                    Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, _dark ? 0.18f : 0.10f)));
            else
                ctx.FillRoundedRectangle(cr, Brush(ctx, ToolbarSoftFill(hot)));
            Color4 border = selected ? Tokens.Accent : hot ? ToolbarAccentText : BorderCol;
            ctx.DrawRoundedRectangle(cr, Brush(ctx, new Color4(border.R, border.G, border.B,
                selected ? 0.95f : hot ? 0.85f : (_dark ? 0.50f : 0.34f))), selected ? 1.5f : hot ? 1.5f : 1f);
            string id = i < g.SectorIds.Length ? g.SectorIds[i] : RadialCatalog.DefaultSectorIds[i];
            string label = $"{RadialCatalog.DirectionNames[i]} · {RadialCatalog.LabelOf(id)}";
            _widgets.Text(ctx, label, chip, 11.5f, Brush(ctx, selected ? ToolbarAccentText : InkCol));
        }
    }

    private void DrawQuickRadialPoolCard(ID2D1DeviceContext ctx, QuickRadialSettingsGeometry g)
    {
        DrawToolbarSoftCard(ctx, RectFromUi(g.PoolCard));
        _widgets.TextLeftMiddle(ctx, "可选功能 · 点击一键放入上方选中方向",
            RectFromUi(g.PoolTitle), 12f, Brush(ctx, InkCol));
        int slot = Math.Clamp(g.SelectedSlot, 0, g.SectorIds.Length - 1);
        string selectedId = g.SectorIds[slot];
        for (int i = 0; i < RadialCatalog.Candidates.Length && i < g.PoolButtons.Length; i++)
        {
            var chip = RectFromUi(g.PoolButtons[i]);
            if (chip.IsEmpty) continue;
            string id = RadialCatalog.Candidates[i].Id;
            bool active = id == selectedId;
            bool usedOther = false;
            if (!active)
                for (int s = 0; s < g.SectorIds.Length; s++)
                    if (s != slot && g.SectorIds[s] == id) { usedOther = true; break; }
            bool hot = _moreHover == MoreHitToolbarRadialPool + i;
            var cr = new RoundedRectangle(new Vortice.RawRectF(chip.MinX, chip.MinY, chip.MaxX, chip.MaxY), 8f, 8f);
            if (active)
                ctx.FillRoundedRectangle(cr, Brush(ctx, Tokens.Accent));
            else if (usedOther)
                ctx.FillRoundedRectangle(cr, Brush(ctx, new Color4(
                    Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, _dark ? 0.14f : 0.08f)));
            else
                ctx.FillRoundedRectangle(cr, Brush(ctx, ToolbarSoftFill(hot)));
            Color4 border = active ? Tokens.Accent : usedOther ? ToolbarAccentText
                : hot ? ToolbarAccentText : BorderCol;
            float alpha = active ? 0.9f : usedOther ? 0.30f : hot ? 0.85f : (_dark ? 0.45f : 0.28f);
            ctx.DrawRoundedRectangle(cr, Brush(ctx, new Color4(border.R, border.G, border.B, alpha)),
                active || hot ? 1.5f : 1f);
            _widgets.Text(ctx, RadialCatalog.Candidates[i].Label, chip, 11.5f,
                Brush(ctx, active ? Tokens.AccentInk : InkCol));
        }
    }

    private void DrawToolbarDragGhost(ID2D1DeviceContext ctx, ToolbarSettingsGeometry g)
    {
        if (!_order.Dragging || _order.PressCell <= 0) return;
        if (_order.Drop > 0)
        {
            var target = MoreChipRect(_order.Drop);
            if (!target.IsEmpty)
                ctx.DrawRoundedRectangle(
                    new RoundedRectangle(new Vortice.RawRectF(target.MinX, target.MinY, target.MaxX, target.MaxY), 8f, 8f),
                    Brush(ctx, Tokens.Accent), 2f);
        }
        else if (ToolbarSettingsLayout.TryDropZone(_order.Drop, out var dropZone))
        {
            var card = RectFromUi(g.Cards[(int)dropZone]);
            if (!card.IsEmpty)
                ctx.DrawRoundedRectangle(
                    new RoundedRectangle(new Vortice.RawRectF(card.MinX, card.MinY, card.MaxX, card.MaxY), 10f, 10f),
                    Brush(ctx, Tokens.Accent), 2f);
        }
        const float side = ToolbarSettingsLayout.ChipH;
        var pr = new RectF
        {
            MinX = _order.Pointer.X - side * 0.5f, MinY = _order.Pointer.Y - side * 0.5f,
            MaxX = _order.Pointer.X + side * 0.5f, MaxY = _order.Pointer.Y + side * 0.5f,
        };
        var rr = new RoundedRectangle(new Vortice.RawRectF(pr.MinX, pr.MinY, pr.MaxX, pr.MaxY), 9f, 9f);
        ctx.FillRoundedRectangle(rr, Brush(ctx, _dark ? Tokens.PopoverPanelDark : Tokens.PopoverPanelLight));
        ctx.DrawRoundedRectangle(rr, Brush(ctx, Tokens.Accent), 1.5f);
        DrawCellIcon(ctx, _order.PressCell, pr, 20f,
            new Color4(InkCol.R, InkCol.G, InkCol.B, 0.78f), false, _host.State);
    }

    // ---- 设置 → 手势与滚轮（2026-12-29）-------------------------------------

    private static string MultiFingerActionValue(MultiFingerAction action) => action switch
    {
        MultiFingerAction.Erase => "临时橡皮擦",
        MultiFingerAction.Select => "点选 / 框选",
        MultiFingerAction.Radial => "呼出快捷盘",
        _ => "关闭",
    };

    private static string GestureRowValue(Row kind, in UiState st) => kind switch
    {
        Row.WheelPpt => st.WheelPpt switch
        {
            WheelAction.PageFlip => "翻页",
            WheelAction.Scroll => "滚动墨迹",
            _ => "关闭",
        },
        Row.WheelBoard => st.WheelBoard switch
        {
            WheelAction.Scroll => "平滑滚动",
            WheelAction.PageFlip => "整页翻页",
            _ => "关闭",
        },
        Row.WheelDesktop => st.WheelDesktop == WheelAction.Scroll ? "滚动墨迹" : "关闭",
        Row.TouchMode => st.TouchGesturesOn ? "手势" : "仅单指书写",
        Row.LongPressSelect => st.LongPressSelectOn ? "点选 / 框选" : "关闭",
        Row.TwoFingerPinch => st.TwoFingerPinch switch
        {
            TwoFingerPinchAction.All => "缩放画布与对象",
            TwoFingerPinchAction.SelectionOnly => "仅缩放对象",
            _ => "关闭",
        },
        Row.TwoFingerVerticalAnno => st.TwoFingerVerticalAnno switch
        {
            TwoFingerVerticalAction.Scroll => "滚动墨迹",
            TwoFingerVerticalAction.PageFlip => "翻页",
            _ => "关闭",
        },
        Row.TwoFingerVerticalBoard => st.TwoFingerVerticalBoard switch
        {
            TwoFingerVerticalAction.Scroll => "滚动视野",
            TwoFingerVerticalAction.PageFlip => "整页翻页",
            _ => "关闭",
        },
        Row.TwoFingerHorizontal => st.TwoFingerHorizontalFlip ? "翻页" : "关闭",
        Row.TwoFingerRadial => st.TwoFingerRadial ? "呼出快捷盘" : "关闭",
        Row.ThreeFingerAction => MultiFingerActionValue(st.ThreeFingerAction),
        Row.FourFingerAction => MultiFingerActionValue(st.FourFingerAction),
        Row.PalmErase => st.PalmEraseOn ? "临时橡皮擦" : "关闭",
        _ => null,
    };

    private static bool IsWheelGroupDefault(in UiState st)
        => st.WheelPpt == WheelAction.PageFlip
           && st.WheelBoard == WheelAction.Scroll
           && st.WheelDesktop == WheelAction.Scroll;

    private static bool IsTouchGroupDefault(in UiState st)
        => st.TouchGesturesOn && st.LongPressSelectOn
           && st.TwoFingerPinch == TwoFingerPinchAction.All
           && st.TwoFingerVerticalAnno == TwoFingerVerticalAction.Scroll
           && st.TwoFingerVerticalBoard == TwoFingerVerticalAction.Scroll
           && st.TwoFingerHorizontalFlip && st.TwoFingerRadial
           && st.ThreeFingerAction == MultiFingerAction.Erase
           && st.FourFingerAction == MultiFingerAction.Off
           && st.PalmEraseOn;

    private int GestureWheelResetHitAt(float x, float y)
    {
        if (_settingsCat != SettingsCategory.GesturesWheel) return MoreHitNone;
        var g = EnsureGestureWheelGeometry();
        for (int i = 0; i < g.ResetLinks.Length; i++)
        {
            var r = RectFromUi(g.ResetLinks[i]);
            if (!r.IsEmpty && r.Contains(x, y))
                return i == 0 ? MoreHitGesturesResetWheel : MoreHitGesturesResetTouch;
        }
        return MoreHitNone;
    }

    private static bool IsGestureWheelResetHit(int hit)
        => hit == MoreHitGesturesResetWheel || hit == MoreHitGesturesResetTouch;

    private void DrawGestureWheelSection(ID2D1DeviceContext ctx)
    {
        var g = EnsureGestureWheelGeometry();
        var st = _host?.State ?? default;
        var wheelCard = RectFromUi(g.CardRects[0]);
        var touchCard = RectFromUi(g.CardRects[1]);
        DrawSettingsCard(ctx, wheelCard);
        DrawSettingsCard(ctx, touchCard);
        for (int i = GestureWheelLayout.WheelGroupStart;
             i < GestureWheelLayout.WheelGroupStart + GestureWheelLayout.WheelGroupCount - 1; i++)
            DrawSettingsRowDivider(ctx, wheelCard, RectFromUi(g.Rows[i]).MaxY);
        for (int i = GestureWheelLayout.SingleGroupStart;
             i < GestureWheelLayout.SingleGroupStart + GestureWheelLayout.SingleGroupCount - 1; i++)
            DrawSettingsRowDivider(ctx, touchCard, RectFromUi(g.Rows[i]).MaxY);
        for (int i = GestureWheelLayout.MultiGroupStart;
             i < GestureWheelLayout.MultiGroupStart + GestureWheelLayout.MultiGroupCount - 1; i++)
            DrawSettingsRowDivider(ctx, touchCard, RectFromUi(g.Rows[i]).MaxY);

        DrawGestureGroupHead(ctx, g, 0, "鼠标滚轮（画笔/批注态）", IsWheelGroupDefault(st));
        DrawGestureGroupHead(ctx, g, 1, "触控手势", IsTouchGroupDefault(st));

        var hint = RectFromUi(g.HintRect);
        if (!hint.IsEmpty && hint.MaxY > SettingsViewportTop() && hint.MinY < SettingsViewportBottom())
        {
            _widgets.Text(ctx, "提示：若三指 / 四指手势不响应，请在 Windows 触摸设置中关闭系统三指与四指手势。",
                new RectF
                {
                    MinX = hint.MinX, MinY = hint.MinY + 1f,
                    MaxX = hint.MaxX, MaxY = hint.MaxY,
                },
                10f, Brush(ctx, new Color4(MutedCol.R, MutedCol.G, MutedCol.B, 0.86f)), center: false);
        }

        DrawGestureSubHead(ctx, g, 0, "单指与双指");
        DrawGestureSubHead(ctx, g, 1, "多指与手掌");
        for (int i = 0; i < GestureWheelLayout.RowCount && i < SettingsGestureRows.Length; i++)
            DrawGestureWheelRow(ctx, g, i, SettingsGestureRows[i], st);
    }

    private void DrawGestureSubHead(ID2D1DeviceContext ctx, GestureWheelGeometry g,
        int index, string title)
    {
        var r = RectFromUi(g.SubHeads[index]);
        if (r.IsEmpty || r.MaxY <= SettingsViewportTop() || r.MinY >= SettingsViewportBottom()) return;
        _widgets.Text(ctx, title, new RectF
        {
            MinX = r.MinX, MinY = r.MinY, MaxX = r.MaxX, MaxY = r.MaxY,
        }, 11.5f, Brush(ctx, new Color4(MutedCol.R, MutedCol.G, MutedCol.B, 0.95f)), center: false);
    }

    private void DrawGestureGroupHead(ID2D1DeviceContext ctx, GestureWheelGeometry g,
        int group, string title, bool isDefault)
    {
        var head = RectFromUi(g.GroupHeads[group]);
        var reset = RectFromUi(g.ResetLinks[group]);
        var titleBox = new RectF
        {
            MinX = head.MinX + 2f, MinY = head.MinY,
            MaxX = reset.IsEmpty ? head.MaxX - 4f : reset.MinX - 8f, MaxY = head.MaxY,
        };
        _widgets.TextLeftMiddle(ctx, title, titleBox, 12f, Brush(ctx, MutedCol));

        if (reset.IsEmpty) return;
        int hit = group == 0 ? MoreHitGesturesResetWheel : MoreHitGesturesResetTouch;
        bool hot = _moreHover == hit;
        if (hot)
            ctx.FillRoundedRectangle(
                new RoundedRectangle(new Vortice.RawRectF(reset.MinX, reset.MinY,
                    reset.MaxX, reset.MaxY), 6f, 6f),
                Brush(ctx, HoverCol));
        Color4 col = isDefault
            ? new Color4(MutedCol.R, MutedCol.G, MutedCol.B, 0.72f)
            : ToolbarAccentText;
        _widgets.Text(ctx, "恢复默认", reset, 11.5f, Brush(ctx, hot ? Tokens.Accent : col), center: true);
    }

    private void DrawGestureWheelRow(ID2D1DeviceContext ctx, GestureWheelGeometry g,
        int slot, Row kind, in UiState st)
    {
        var r = RectFromUi(g.Rows[slot]);
        if (r.MaxY <= SettingsViewportTop() || r.MinY >= SettingsViewportBottom()) return;
        var cap = RectFromUi(g.Capsules[slot]);
        int rowIdx = RowIndex(kind);
        if (rowIdx < 0) return;
        bool disabled = IsGestureRowDisabled(kind, st);
        bool hot = !disabled && _moreHover == MoreHitRow + rowIdx;
        if (hot)
            ctx.FillRoundedRectangle(
                new RoundedRectangle(new Vortice.RawRectF(
                    r.MinX + 6f, r.MinY + 2f, r.MaxX - 6f, r.MaxY - 2f), 7f, 7f),
                Brush(ctx, HoverCol));

        Color4 labelCol = disabled
            ? new Color4(MutedCol.R, MutedCol.G, MutedCol.B, 0.58f) : InkCol;
        var labelBox = new RectF
        {
            MinX = r.MinX + SettingsCardPadX, MinY = r.MinY,
            MaxX = MathF.Max(r.MinX + SettingsCardPadX, cap.MinX - 10f), MaxY = r.MaxY,
        };
        _widgets.TextLeftMiddle(ctx, Rows[rowIdx].Label, labelBox, 12f, Brush(ctx, labelCol));

        if (cap.IsEmpty) return;
        var cr = new RoundedRectangle(new Vortice.RawRectF(cap.MinX, cap.MinY, cap.MaxX, cap.MaxY), 9f, 9f);
        Color4 fill = disabled
            ? new Color4(BorderCol.R, BorderCol.G, BorderCol.B, 0.06f)
            : new Color4(BorderCol.R, BorderCol.G, BorderCol.B, hot ? 0.16f : 0.10f);
        ctx.FillRoundedRectangle(cr, Brush(ctx, fill));
        Color4 border = disabled
            ? new Color4(BorderCol.R, BorderCol.G, BorderCol.B, 0.30f)
            : hot ? Tokens.Accent : BorderCol;
        ctx.DrawRoundedRectangle(cr, Brush(ctx, border), hot ? 1.5f : 1f);
        string value = GestureRowValue(kind, st) ?? "";
        Color4 valCol = disabled
            ? new Color4(MutedCol.R, MutedCol.G, MutedCol.B, 0.55f)
            : hot ? ToolbarAccentText : InkCol;
        _widgets.Text(ctx, value, cap, 11.5f, Brush(ctx, valCol), center: true);
    }

    // ---- 自检钩子 ------------------------------------------------------------
    /// <summary>自检用：切到「工具栏 → 浮动条布局」子页签，并立刻打开摆条预览。</summary>
    internal void OpenBarsTabForTest()
    {
        _settingsCat = SettingsCategory.Toolbar;
        _toolbarUi.SubTab = 1;
        _settingsScroll = 0f;
        SyncPageBarPreview();
        SyncRadialPreview();
        Invalidate();
    }

    /// <summary>自检用：浮动条里某一条的某个控件（先切到「工具栏 → 浮动条布局」）。</summary>
    internal RectF BarPartRectForTest(BarKind kind, BarPart part) => RectFromUi(EnsureBarsGeometry().Cards[(int)kind][part]);
    internal RectF BarCardRectForTest(BarKind kind) => RectFromUi(EnsureBarsGeometry().Cards[(int)kind].Card);
    internal RectF BarLockSwitchRectForTest => RectFromUi(EnsureBarsGeometry().LockSwitch);
    internal RectF BarLockLabelRectForTest => RectFromUi(EnsureBarsGeometry().LockLabel);
    internal RectF BarsHintRectForTest => RectFromUi(EnsureBarsGeometry().Hint);
    internal int MoreHitBarsLockForTest => MoreHitBarsLock;
    internal int ToolbarSubTabForTest => _toolbarUi.SubTab;
    internal bool BarsTabShownForTest => BarsSectionShown();
    internal RectF ToolbarSubTabTrackRectForTest => RectFromUi(ToolbarSubTabTrackRect());
    internal RectF ToolbarSubTabRectForTest(int i) => RectFromUi(ToolbarSubTabRect(Math.Clamp(i, 0, 1)));
    internal RectF ToolbarLabelsSwitchRectForTest
        => RectFromUi(EnsureToolbarSettingsGeometry().ControlSwitches[0]);
    internal RectF ToolbarSecondarySwitchRectForTest
        => RectFromUi(EnsureToolbarSettingsGeometry().ControlSwitches[1]);
    internal RectF ToolbarControlCardRectForTest
        => RectFromUi(EnsureToolbarSettingsGeometry().ControlCard);
    internal RectF ToolbarControlRowRectForTest(int i)
        => RectFromUi(EnsureToolbarSettingsGeometry().ControlRows[Math.Clamp(i, 0, 1)]);
    internal RectF ToolbarProfileLabelRectForTest
        => RectFromUi(EnsureToolbarSettingsGeometry().ProfileLabel);
    internal RectF ToolbarProfileTrackRectForTest
        => RectFromUi(EnsureToolbarSettingsGeometry().ProfileTrack);
    internal RectF ToolbarLayoutPresetRectForTest(int i)
        => RectFromUi(EnsureToolbarSettingsGeometry().LayoutPresets[Math.Clamp(i, 0, 4)]);
    internal RectF ToolbarPresetResetRectForTest
        => RectFromUi(EnsureToolbarSettingsGeometry().LayoutPresetReset);
    internal int ToolbarActiveLayoutPresetForTest => EnsureToolbarSettingsGeometry().ActiveLayoutPreset;
    internal RectF ToolbarDotRowRectForTest
        => RectFromUi(EnsureQuickRadialGeometry().DotRow);
    /// <summary>自检用：呼出盘总开关那一行（在小白点一行上面）。</summary>
    internal RectF ToolbarRadialMasterRowRectForTest
        => RectFromUi(EnsureQuickRadialGeometry().MasterRow);
    internal bool ToolbarRadialMasterOnForTest => EnsureQuickRadialGeometry().RadialPaletteOn;
    internal RectF ToolbarRadialLabelsRowRectForTest
        => RectFromUi(EnsureQuickRadialGeometry().LabelsRow);
    internal RectF ToolbarRadialDotCardRectForTest
        => RectFromUi(EnsureQuickRadialGeometry().DotCard);
    internal RectF ToolbarRadialSectorsCardRectForTest
        => RectFromUi(EnsureQuickRadialGeometry().SectorsCard);
    internal RectF ToolbarRadialPoolCardRectForTest
        => RectFromUi(EnsureQuickRadialGeometry().PoolCard);
    internal RectF ToolbarRadialResetRectForTest
        => RectFromUi(EnsureQuickRadialGeometry().ResetLink);
    internal RectF ToolbarRadialSectorRectForTest(int i)
        => RectFromUi(EnsureQuickRadialGeometry().SectorButtons[Math.Clamp(i, 0, 7)]);
    internal RectF ToolbarRadialPoolRectForTest(int i)
        => RectFromUi(EnsureQuickRadialGeometry().PoolButtons[Math.Clamp(i, 0, RadialCatalog.Candidates.Length - 1)]);
    internal int ToolbarRadialSelectedSlotForTest => EnsureQuickRadialGeometry().SelectedSlot;
    internal int ToolbarChipZoneForTest(int cell)
    {
        var g = EnsureToolbarSettingsGeometry();
        return g.Groups.TryZoneOf(cell, out var zone) ? (int)zone : -1;
    }
    internal float ToolbarSectionHeightForTest => EnsureToolbarSettingsGeometry().ContentHeight;
    internal float QuickRadialSectionHeightForTest => EnsureQuickRadialGeometry().ContentHeight;
    internal void SetSettingsScrollForTest(float y) => ScrollSettingsTo(y);

    // =====================================================================
    //  设置 → 快捷键（可视化自定义 + 实时双层冲突检测 + 录入态）
    // =====================================================================

    private float HotkeyInfoTopContent() => MoreGroupHeadH;

    private float HotkeyCard1TopContent()
        => MoreGroupHeadH + HotkeyInfoH + SettingsGroupHeadH;

    private float HotkeyCard1Height()
        => SettingsCardPadY * 2f + HotkeyGlobalCount * HotkeyRowH;

    private float HotkeyCard2TopContent()
        => HotkeyCard1TopContent() + HotkeyCard1Height() + SettingsGroupGap + SettingsGroupHeadH;

    private float HotkeyCard2Height()
        => SettingsCardPadY * 2f + (HotkeyRows.Length - HotkeyGlobalCount) * AnnotationHotkeyRowH;

    private float HotkeysSectionContentH()
        => HotkeyCard2TopContent() + HotkeyCard2Height() + SettingsContentBottomPad;

    private float HotkeyRowContentY(int i)
    {
        if (i < HotkeyGlobalCount)
            return HotkeyCard1TopContent() + SettingsCardPadY + i * HotkeyRowH;
        return HotkeyCard2TopContent() + SettingsCardPadY + (i - HotkeyGlobalCount) * AnnotationHotkeyRowH;
    }

    private RectF HotkeyRowRect(int i) => new()
    {
        MinX = SettingsContentLeft(), MinY = SettingsY(HotkeyRowContentY(i)),
        MaxX = SettingsContentLeft() + SettingsContentW(),
        MaxY = SettingsY(HotkeyRowContentY(i)) + (i < HotkeyGlobalCount ? HotkeyRowH : AnnotationHotkeyRowH),
    };

    private RectF HotkeysResetAllRect()
    {
        const float w = 104f, h = 20f;
        float y = SettingsY(0f) + (MoreGroupHeadH - h) * 0.5f;
        float x = SettingsContentLeft() + SettingsContentW() - w;
        return new RectF { MinX = x, MinY = y, MaxX = x + w, MaxY = y + h };
    }

    private void HotkeyRowRects(int i, out RectF capsule, out RectF clear, out RectF reset)
    {
        var row = HotkeyRowRect(i);
        float cy = row.MinY + HotkeyRowH * 0.5f;
        float half = HotkeyBtnSize * 0.5f;
        reset = new RectF
        {
            MinX = row.MaxX - SettingsCardPadX - HotkeyBtnSize, MinY = cy - half,
            MaxX = row.MaxX - SettingsCardPadX, MaxY = cy + half,
        };
        clear = new RectF
        {
            MinX = reset.MinX - HotkeyBtnGap - HotkeyBtnSize, MinY = cy - half,
            MaxX = reset.MinX - HotkeyBtnGap, MaxY = cy + half,
        };
        float avail = clear.MinX - HotkeyBtnGap - (row.MinX + SettingsCardPadX);
        float capW = MathF.Min(172f, MathF.Max(96f, avail - 110f));
        capsule = new RectF
        {
            MinX = clear.MinX - HotkeyBtnGap - capW, MinY = cy - 15f,
            MaxX = clear.MinX - HotkeyBtnGap, MaxY = cy + 15f,
        };
    }

    private RectF HotkeyScopeRect(int i)
    {
        if (i < HotkeyGlobalCount) return RectF.Empty;
        var row = HotkeyRowRect(i);
        return new RectF { MinX = row.MinX + SettingsCardPadX, MinY = row.MinY + HotkeyRowH,
                           MaxX = row.MaxX - SettingsCardPadX, MaxY = row.MaxY - 2f };
    }

    internal bool RevealHotkeyScopeForTest(KeyAction action)
    {
        int i = Array.FindIndex(HotkeyRows, row => !row.IsGlobal && row.Action == action);
        if (i < 0) return false;
        ScrollSettingsTo(_settingsScroll + HotkeyScopeRect(i).MinY - SettingsViewportTop() - 80f);
        var rect = HotkeyScopeRect(i);
        return HotkeysHitAt((rect.MinX + rect.MaxX) * 0.5f, (rect.MinY + rect.MaxY) * 0.5f) == MoreHitHotkeyScopeBase + i;
    }

    private static bool IsHotkeySettingsHit(int hit)
        => hit == MoreHitHotkeysResetAll
           || (hit >= MoreHitHotkeyRowBase && hit < MoreHitHotkeyRowBase + HotkeyRows.Length)
           || (hit >= MoreHitHotkeyClearBase && hit < MoreHitHotkeyClearBase + HotkeyRows.Length)
           || (hit >= MoreHitHotkeyResetBase && hit < MoreHitHotkeyResetBase + HotkeyRows.Length)
           || (hit >= MoreHitHotkeyScopeBase + HotkeyGlobalCount && hit < MoreHitHotkeyScopeBase + HotkeyRows.Length);

    private static string HotkeyActionId(int hit)
    {
        if (hit == MoreHitHotkeysResetAll) return "settings.hotkeys.resetAll";
        if (hit >= MoreHitHotkeyScopeBase) return $"settings.hotkeys.scope.a.{HotkeyRows[hit - MoreHitHotkeyScopeBase].Action}";
        int index = hit >= MoreHitHotkeyClearBase ? hit - (hit >= MoreHitHotkeyResetBase
            ? MoreHitHotkeyResetBase : MoreHitHotkeyClearBase) : hit - MoreHitHotkeyRowBase;
        string op = hit >= MoreHitHotkeyResetBase ? "reset" : hit >= MoreHitHotkeyClearBase ? "clear" : "record";
        var row = HotkeyRows[Math.Clamp(index, 0, HotkeyRows.Length - 1)];
        return $"settings.hotkeys.{op}.{(row.IsGlobal ? "g" : "a")}.{row.Action}";
    }

    private int HotkeysHitAt(float x, float y)
    {
        if (_settingsCat != SettingsCategory.Hotkeys) return MoreHitNone;
        if (HotkeysResetAllRect().Contains(x, y)) return MoreHitHotkeysResetAll;
        for (int i = 0; i < HotkeyRows.Length; i++)
        {
            HotkeyRowRects(i, out var capsule, out var clear, out var reset);
            if (capsule.Contains(x, y)) return MoreHitHotkeyRowBase + i;
            if (clear.Contains(x, y)) return MoreHitHotkeyClearBase + i;
            if (reset.Contains(x, y)) return MoreHitHotkeyResetBase + i;
            if (i >= HotkeyGlobalCount && HotkeyScopeRect(i).Contains(x, y)) return MoreHitHotkeyScopeBase + i;
        }
        return MoreHitNone;
    }

    private HotkeyView HotkeyRowView(int i)
    {
        if (_host == null || i < 0 || i >= HotkeyRows.Length) return default;
        var row = HotkeyRows[i];
        return _host.GetHotkeyView(row.IsGlobal, row.Action);
    }

    private void SetHotkeyFeedback(string text, bool isError, int row = -1)
    {
        _hotkeyFeedback.Set(text, isError, row);
        Invalidate();
    }

    private void StopHotkeyRecording(bool clearFeedback)
    {
        bool wasRecording = _hotkeyRecordIndex >= 0;
        _hotkeyRecordIndex = -1;
        _hotkeyFeedback.PendingScope = false;
        // 录入结束/取消/清空/关闭：立即卸掉低级键盘钩子（稳态零钩子）。
        _host?.Commands.SetHotkeyCaptureActive(false);
        if (!wasRecording) return;
        if (clearFeedback) _hotkeyFeedback.Clear();
        Invalidate();
    }

    internal void CancelHotkeyRecording() => StopHotkeyRecording(false);

    internal bool HotkeyRecordingActiveForTest => _hotkeyRecordIndex >= 0;

    /// <summary>自检：直接进入第 index 行快捷键录入态（等同于点中胶囊）。</summary>
    internal bool StartHotkeyRecordingForTest(int index)
    {
        if (index < 0 || index >= HotkeyRows.Length) return false;
        StartHotkeyRecording(index, pendingScope: false);
        return _hotkeyRecordIndex >= 0;
    }

    /// <summary>
    /// 点「全局生效」小框。规矩只有两条：**每点一下，这一行都要有看得见的变化；勾 = 键现在真能用**。
    /// 勾不上的（没键、单键、撞键、被别的程序占着）不再直接拒绝，而是当场开始录键，
    /// 录到能用的就顺手勾上（2026-12-31、2027-01-01 两次反馈"小框点不了"都是死在拒绝上）。
    /// </summary>
    private void ToggleHotkeyScope(int i)
    {
        if (_host == null) return;
        if (_hotkeyRecordIndex == i && _hotkeyFeedback.PendingScope)
        {
            StopHotkeyRecording(true);               // 正等着录键时再点一下 = 不录了
            return;
        }
        bool told = _hotkeyFeedback.Row == i && !_hotkeyFeedback.IsError;
        StopHotkeyRecording(false);
        var view = HotkeyRowView(i);
        if (view.AlreadyGlobal)
        {
            if (told) SetHotkeyFeedback("", false);
            else SetHotkeyFeedback($"要关掉，请清空上面「{HotkeyGlobalRowLabel(i)}」那一行", false, i);
            return;
        }
        if (!view.AnnotationGlobal && !string.IsNullOrEmpty(view.GlobalBlocked))
        {
            StartHotkeyRecording(i, pendingScope: true);
            return;
        }
        bool enable = !view.AnnotationGlobal;
        if (_host.Commands.SetAnnotationGlobal(HotkeyRows[i].Action, enable, out string error))
        {
            SetHotkeyFeedback("", false);            // 勾本身就是变化，不用再念一遍
            return;
        }
        StartHotkeyRecording(i, pendingScope: true);
        SetHotkeyFeedback(error, true, i);
    }

    private static string HotkeyGlobalRowLabel(int i)
    {
        for (int g = 0; g < HotkeyGlobalCount; g++)
            if (HotkeyRows[g].Action == HotkeyRows[i].Action) return HotkeyRows[g].Label;
        return "";
    }

    private void StartHotkeyRecording(int index, bool pendingScope)
    {
        _hotkeyRecordIndex = index;
        _hotkeyFeedback.Clear();
        _hotkeyFeedback.PendingScope = pendingScope;
        _host?.Commands.SetHotkeyCaptureActive(true);
        Invalidate();
    }

    private void ActivateHotkeyHit(int hit)
    {
        if (hit == MoreHitHotkeysResetAll)
        {
            _host?.Commands.ResetAllHotkeys();
            StopHotkeyRecording(false);
            SetHotkeyFeedback("已全部恢复默认键位", false);
            return;
        }
        if (hit >= MoreHitHotkeyScopeBase + HotkeyGlobalCount && hit < MoreHitHotkeyScopeBase + HotkeyRows.Length)
        {
            ToggleHotkeyScope(hit - MoreHitHotkeyScopeBase);
            return;
        }
        if (hit >= MoreHitHotkeyRowBase && hit < MoreHitHotkeyRowBase + HotkeyRows.Length)
        {
            StartHotkeyRecording(hit - MoreHitHotkeyRowBase, pendingScope: false);
            return;
        }
        if (hit >= MoreHitHotkeyClearBase && hit < MoreHitHotkeyClearBase + HotkeyRows.Length)
            ClearHotkeyRow(hit - MoreHitHotkeyClearBase);
        else if (hit >= MoreHitHotkeyResetBase && hit < MoreHitHotkeyResetBase + HotkeyRows.Length)
            ResetHotkeyRow(hit - MoreHitHotkeyResetBase);
    }

    private void ClearHotkeyRow(int index)
    {
        if (index < 0 || index >= HotkeyRows.Length) return;
        var row = HotkeyRows[index];
        string err = "";
        bool ok = _host != null && _host.Commands.ClearHotkey(row.IsGlobal, row.Action, out err);
        StopHotkeyRecording(false);
        if (!ok) { SetHotkeyFeedback(string.IsNullOrEmpty(err) ? "清空键位失败" : err, true, index); return; }
        SetHotkeyFeedback($"已清空「{row.Label}」", false);
    }

    private void ResetHotkeyRow(int index)
    {
        if (index < 0 || index >= HotkeyRows.Length) return;
        var row = HotkeyRows[index];
        string err = "";
        bool ok = _host != null && _host.Commands.ResetHotkey(row.IsGlobal, row.Action, out err);
        StopHotkeyRecording(false);
        if (!ok) { SetHotkeyFeedback(string.IsNullOrEmpty(err) ? "恢复默认失败" : err, true, index); return; }
        SetHotkeyFeedback($"已恢复默认「{row.Label}」", false);
    }

    private bool HandleHotkeyRecordingKey(int vk, bool ctrl, bool shift, bool alt, bool repeat)
    {
        if (repeat) return true;
        // 单独修饰键忽略（等主键到来）
        if (vk is 0x10 or 0x11 or 0x12 or 0x5B or 0x5C or 0xA0 or 0xA1 or 0xA2 or 0xA3 or 0xA4 or 0xA5)
            return true;
        if (_hotkeyRecordIndex < 0 || _hotkeyRecordIndex >= HotkeyRows.Length)
        { StopHotkeyRecording(true); return true; }
        int index = _hotkeyRecordIndex;
        var row = HotkeyRows[index];
        bool bare = !ctrl && !alt && !shift;
        if (vk == 0x1B && bare) { StopHotkeyRecording(true); return true; }
        if ((vk == 0x08 || vk == 0x2E) && bare) { ClearHotkeyRow(index); return true; }
        if (row.IsGlobal && !ctrl && !alt)
        {
            SetHotkeyFeedback("全局热键必须包含 Ctrl 或 Alt（避免抢走正常打字）", true, index);
            return true;
        }
        uint mods = 0;
        if (ctrl) mods |= HotkeyMods.Ctrl;
        if (alt) mods |= HotkeyMods.Alt;
        if (shift) mods |= HotkeyMods.Shift;
        string err = "";
        bool scope = _hotkeyFeedback.PendingScope;
        bool ok = _host != null && (scope
            ? _host.Commands.TrySetAnnotationGlobalHotkey(row.Action, mods, (uint)vk, out err)
            : _host.Commands.TrySetHotkey(row.IsGlobal, row.Action, mods, (uint)vk, out err));
        if (!ok)
        {
            // 不退出录入：原因写在这一行，换一个键接着按就行。
            SetHotkeyFeedback(string.IsNullOrEmpty(err) ? "设置快捷键失败" : err, true, index);
            return true;
        }
        StopHotkeyRecording(false);
        var view = HotkeyRowView(index);
        SetHotkeyFeedback($"已设置「{row.Label}」：{(view.IsBound ? view.ChordText : "未绑定")}"
                          + (scope ? "，并已全局生效" : ""), false);
        return true;
    }

    /// <summary>设置页录入态：已注册的全局热键以 WM_HOTKEY 到达时也交给录入处理器。</summary>
    public bool HandleUiHotkey(uint modifiers, uint vk)
    {
        if (!_moreOpen || _morePage != MorePage.Settings || _hotkeyRecordIndex < 0) return false;
        bool ctrl = (modifiers & HotkeyMods.Ctrl) != 0;
        bool alt = (modifiers & HotkeyMods.Alt) != 0;
        bool shift = (modifiers & HotkeyMods.Shift) != 0;
        return HandleHotkeyRecordingKey((int)vk, ctrl, shift, alt, false);
    }

    private void DrawHotkeysResetAllLink(ID2D1DeviceContext ctx)
    {
        var r = HotkeysResetAllRect();
        const string text = "全部恢复默认";
        float tw = _widgets.Measure(text, 11.5f);
        var box = new RectF
        {
            MinX = r.MaxX - tw - 2f, MinY = r.MinY, MaxX = r.MaxX - 2f, MaxY = r.MaxY,
        };
        bool hot = _moreHover == MoreHitHotkeysResetAll;
        _widgets.Text(ctx, text, box, 11.5f,
            Brush(ctx, hot ? Tokens.Accent : Tokens.Accent), center: false);
    }

    private void DrawHotkeysSettingsSection(ID2D1DeviceContext ctx)
    {
        DrawHotkeysResetAllLink(ctx);
        float top = SettingsY(HotkeyInfoTopContent());
        var info = new RectF
        {
            MinX = SettingsContentLeft(), MinY = top,
            MaxX = SettingsContentLeft() + SettingsContentW(), MaxY = top + HotkeyInfoH,
        };
        string infoText;
        Color4 infoCol = MutedCol;
        var warn = new Color4(0.85f, 0.22f, 0.22f, 1f);
        if (_hotkeyRecordIndex >= 0 && _hotkeyRecordIndex < HotkeyRows.Length)
        {
            infoText = $"正在录入「{HotkeyRows[_hotkeyRecordIndex].Label}」：请按下组合键… Esc 取消 / Backspace/Delete 清空";
            infoCol = Tokens.Accent;
        }
        else if (!string.IsNullOrEmpty(_hotkeyFeedback.Text))
        {
            infoText = _hotkeyFeedback.Text;
            infoCol = _hotkeyFeedback.IsError ? warn : Tokens.Accent;
        }
        else
        {
            string failure = "";
            for (int i = 0; i < HotkeyGlobalCount; i++)
            {
                var v = HotkeyRowView(i);
                if (v.HasFailure) { failure = v.Failure; break; }
            }
            if (!string.IsNullOrEmpty(failure))
            {
                infoText = "⚠ " + failure + "（可在下方重新录入或恢复默认）";
                infoCol = warn;
            }
            else infoText = "点击键位胶囊录入组合键；✕ 清空此键；↺ 恢复默认";
        }
        _widgets.TextLeftMiddle(ctx, infoText, info, 11.5f, Brush(ctx, infoCol));

        DrawHotkeysGroup(ctx, 0, "全局热键（穿透与任意软件中生效）");
        DrawHotkeysGroup(ctx, 1, "批注模式快捷键（可选穿透时全局生效）");
        for (int i = 0; i < HotkeyRows.Length; i++) DrawHotkeyRow(ctx, i);
    }

    private void DrawHotkeysGroup(ID2D1DeviceContext ctx, int group, string title)
    {
        int count = group == 0 ? HotkeyGlobalCount : HotkeyRows.Length - HotkeyGlobalCount;
        float cardTopContent = group == 0 ? HotkeyCard1TopContent() : HotkeyCard2TopContent();
        float headTop = cardTopContent - SettingsGroupHeadH;
        float left = SettingsContentLeft();
        float width = SettingsContentW();
        DrawSettingsGroupTitle(ctx, new RectF
        {
            MinX = left, MinY = SettingsY(headTop),
            MaxX = left + width, MaxY = SettingsY(headTop) + SettingsGroupHeadH,
        }, title);
        float rowH = group == 0 ? HotkeyRowH : AnnotationHotkeyRowH;
        float cardH = SettingsCardPadY * 2f + count * rowH;
        var card = new RectF
        {
            MinX = left, MinY = SettingsY(cardTopContent),
            MaxX = left + width, MaxY = SettingsY(cardTopContent) + cardH,
        };
        DrawSettingsCard(ctx, card);
        for (int k = 1; k < count; k++)
            DrawSettingsRowDivider(ctx, card,
                SettingsY(cardTopContent + SettingsCardPadY + k * rowH));
    }

    private void DrawHotkeySmallButton(ID2D1DeviceContext ctx, RectF r, string glyph, bool enabled, bool hover)
    {
        var rr = new RoundedRectangle(new Vortice.RawRectF(r.MinX, r.MinY, r.MaxX, r.MaxY), 6f, 6f);
        if (hover && enabled)
            ctx.FillRoundedRectangle(rr, Brush(ctx, HoverCol));
        Color4 col = enabled ? (hover ? Tokens.Accent : InkCol) : new Color4(MutedCol.R, MutedCol.G, MutedCol.B, 0.45f);
        _widgets.Text(ctx, glyph, r, 12f, Brush(ctx, col), center: true);
    }

    /// <summary>小框和它旁边的字：框里画什么、写什么、是不是红字，三件事一处定，绘制和自检读同一份。</summary>
    private (string Mark, string Text, bool IsError, bool Waiting) HotkeyScopeLook(int i, in HotkeyView view)
    {
        const string name = "穿透 / 全局生效";
        bool waiting = _hotkeyRecordIndex == i && _hotkeyFeedback.PendingScope;
        bool mine = _hotkeyFeedback.Row == i && !string.IsNullOrEmpty(_hotkeyFeedback.Text);
        bool failed = (view.AnnotationGlobal || view.AlreadyGlobal) && view.HasFailure;
        string mark = failed ? "!" : view.AnnotationGlobal || view.AlreadyGlobal ? "✓" : "";
        if (mine && _hotkeyFeedback.IsError)
            return (mark, $"{name}：{_hotkeyFeedback.Text}{(waiting ? "（再按一个，或按 Esc 取消）" : "")}", true, waiting);
        if (waiting)
            return (mark, name + "：现在按一个带 Ctrl 或 Alt 的组合键，或 F 键" + (view.IsBound
                ? $"（会换掉 {view.ChordText}，Esc 取消）"
                : HotkeyRows[i].Action == KeyAction.CycleColor && view.CanClear
                    ? "（之后连按画笔键不再换色，Esc 取消）" : "（Esc 取消）"), false, true);
        if (mine) return (mark, $"{name}：{_hotkeyFeedback.Text}", false, false);
        if (failed) return (mark, $"{name}：{view.Failure}，请重新录一个", true, false);
        if (view.AlreadyGlobal) return (mark, $"{name}：和上面「{HotkeyGlobalRowLabel(i)}」同一个键，已经生效", false, false);
        string note = !string.IsNullOrEmpty(view.GlobalBlocked) ? view.GlobalBlocked : view.GlobalCost;
        return (mark, string.IsNullOrEmpty(note) ? name : $"{name}：{note}", false, false);
    }

    /// <summary>自检用：真点一下某一行的小框。</summary>
    internal void ClickHotkeyScopeForTest(KeyAction action)
        => ActivateHotkeyHit(MoreHitHotkeyScopeBase
            + Array.FindIndex(HotkeyRows, row => !row.IsGlobal && row.Action == action));

    /// <summary>自检用：某一行勾选框旁边现在写的字。</summary>
    internal string HotkeyScopeTextForTest(KeyAction action)
    {
        int i = Array.FindIndex(HotkeyRows, row => !row.IsGlobal && row.Action == action);
        return i < 0 ? "" : HotkeyScopeLook(i, HotkeyRowView(i)).Text;
    }

    /// <summary>自检用：某一行小框里现在画的记号（✓ = 真能用，! = 勾着但没生效，空 = 没勾）。</summary>
    internal string HotkeyScopeMarkForTest(KeyAction action)
    {
        int i = Array.FindIndex(HotkeyRows, row => !row.IsGlobal && row.Action == action);
        return i < 0 ? "" : HotkeyScopeLook(i, HotkeyRowView(i)).Mark;
    }

    /// <summary>自检用：快捷键页上全部批注行。</summary>
    internal static KeyAction[] HotkeyScopeActionsForTest
        => HotkeyRows.Where(row => !row.IsGlobal).Select(row => row.Action).ToArray();

    private void DrawHotkeyRow(ID2D1DeviceContext ctx, int i)
    {
        var row = HotkeyRowRect(i);
        if (row.MinY > SettingsViewportBottom() + HotkeyRowH || row.MaxY < SettingsViewportTop() - HotkeyRowH)
            return;                                  // 视口外跳过绘制，减少无谓文字排版
        var rk = HotkeyRows[i];
        var view = HotkeyRowView(i);
        HotkeyRowRects(i, out var cap, out var clear, out var reset);
        bool recording = _hotkeyRecordIndex == i;
        bool rowHot = _moreHover == MoreHitHotkeyRowBase + i
                      || _moreHover == MoreHitHotkeyClearBase + i
                      || _moreHover == MoreHitHotkeyResetBase + i
                      || _moreHover == MoreHitHotkeyScopeBase + i;
        if (rowHot)
            ctx.FillRoundedRectangle(
                new RoundedRectangle(new Vortice.RawRectF(
                    row.MinX + 6f, row.MinY + 2f, row.MaxX - 6f, row.MaxY - 2f), 7f, 7f),
                Brush(ctx, HoverCol));

        // 全局那几行没有第二行字：出错时原因直接跟在名字后面，别只写在滚出视线的页顶。
        bool rowError = rk.IsGlobal && _hotkeyFeedback.IsError && _hotkeyFeedback.Row == i;
        _widgets.TextLeftMiddle(ctx, rowError ? $"{rk.Label}：{_hotkeyFeedback.Text}" : rk.Label,
            new RectF { MinX = row.MinX + SettingsCardPadX, MinY = row.MinY,
                        MaxX = cap.MinX - 10f, MaxY = row.MinY + HotkeyRowH },
            rowError ? 11.5f : 13f, Brush(ctx, rowError ? new Color4(0.85f, 0.22f, 0.22f, 1f) : InkCol));

        var cr = new RoundedRectangle(new Vortice.RawRectF(cap.MinX, cap.MinY, cap.MaxX, cap.MaxY), 8f, 8f);
        Color4 capFill = recording
            ? new Color4(Tokens.Accent.R, Tokens.Accent.G, Tokens.Accent.B, 0.12f)
            : new Color4(BorderCol.R, BorderCol.G, BorderCol.B, 0.10f);
        ctx.FillRoundedRectangle(cr, Brush(ctx, capFill));
        Color4 border = recording ? Tokens.Accent
                       : view.HasFailure ? new Color4(0.85f, 0.22f, 0.22f, 1f)
                       : _moreHover == MoreHitHotkeyRowBase + i ? Tokens.Accent : BorderCol;
        ctx.DrawRoundedRectangle(cr, Brush(ctx, border), recording ? 1.8f : 1f);
        string unbound = string.IsNullOrEmpty(view.UnboundText) ? "未绑定" : view.UnboundText;
        string text = recording ? "请按组合键…" : view.IsBound ? (view.ChordText ?? "") : unbound;
        Color4 textCol = recording ? Tokens.Accent : view.IsBound ? InkCol : MutedCol;
        _widgets.Text(ctx, text, cap, 11.5f, Brush(ctx, textCol), center: true);

        DrawHotkeySmallButton(ctx, clear, "✕", enabled: view.CanClear, hover: _moreHover == MoreHitHotkeyClearBase + i);
        DrawHotkeySmallButton(ctx, reset, "↺", enabled: !view.IsDefault, hover: _moreHover == MoreHitHotkeyResetBase + i);
        if (!rk.IsGlobal)
        {
            var scope = HotkeyScopeRect(i);
            var box = new RectF { MinX = scope.MinX, MinY = scope.MinY + 10f, MaxX = scope.MinX + 20f, MaxY = scope.MinY + 30f };
            var rr = new RoundedRectangle(new Vortice.RawRectF(box.MinX, box.MinY, box.MaxX, box.MaxY), 4f, 4f);
            var (mark, scopeText, scopeError, waiting) = HotkeyScopeLook(i, view);
            var red = new Color4(0.85f, 0.22f, 0.22f, 1f);
            Color4 tone = scopeError ? red : mark.Length > 0 || waiting ? Tokens.Accent : BorderCol;
            // 每一行都点得动，就都画成能点的样子；还缺什么写在旁边。正在等按键的那一行描粗。
            ctx.DrawRoundedRectangle(rr, Brush(ctx, tone), waiting ? 1.8f : 1f);
            if (mark.Length > 0) _widgets.Text(ctx, mark, box, 14f, Brush(ctx, mark == "!" ? red : Tokens.Accent), center: true);
            scope.MinX = box.MaxX + 8f;
            _widgets.TextLeftMiddle(ctx, scopeText, scope, 12f,
                Brush(ctx, scopeError ? red : mark.Length > 0 || waiting ? Tokens.Accent : MutedCol));
        }
    }

    // ---- 设置 → 手势与滚轮：自检钩子（2026-12-29）------------------------------

    internal RectF GestureResetRectForTest(int group)
    {
        var g = EnsureGestureWheelGeometry();
        return RectFromUi(g.ResetLinks[Math.Clamp(group, 0, 1)]);
    }

    internal RectF GestureRowRectForTest(int slot)
    {
        var g = EnsureGestureWheelGeometry();
        return RectFromUi(g.Rows[Math.Clamp(slot, 0, GestureWheelLayout.RowCount - 1)]);
    }

    internal RectF GestureCapsuleRectForTest(int slot)
    {
        var g = EnsureGestureWheelGeometry();
        return RectFromUi(g.Capsules[Math.Clamp(slot, 0, GestureWheelLayout.RowCount - 1)]);
    }

    internal int GestureRowIndexForTest(int slot)
    {
        if (slot < 0 || slot >= SettingsGestureRows.Length) return -1;
        return RowIndex(SettingsGestureRows[slot]);
    }

    internal string GestureRowValueForTest(int slot)
    {
        if (slot < 0 || slot >= SettingsGestureRows.Length) return "";
        return GestureRowValue(SettingsGestureRows[slot], _host?.State ?? default) ?? "";
    }

    internal bool GestureRowGrayForTest(int slot)
    {
        if (slot < 0 || slot >= SettingsGestureRows.Length) return true;
        int idx = RowIndex(SettingsGestureRows[slot]);
        return idx < 0 || IsGrayRow(idx);
    }

    internal string ProfileGesturePrefForTest(string key)
    {
        if (_profileSnapshot?.Preferences == null) return null;
        return _profileSnapshot.Preferences.TryGetValue(key, out var value) ? value : null;
    }

    internal bool HasProfileGesturePrefForTest(string key)
    {
        if (_profileSnapshot?.Preferences == null) return false;
        return _profileSnapshot.Preferences.ContainsKey(key);
    }
}

