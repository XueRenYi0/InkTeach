// [职责] 设置页的「色位取色板」：HSV 面板 + 吸管 + 常用色/最近色网格 + 荧光笔浓度 + Hex 输入。
// [测试] --settingsaudit；--paneltest --more --page 1

using System.Numerics;
using InkEngine;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace InkUi;

/// <summary>
/// 色位取色板（2026-12-08 从 `FullUi.Settings.cs` 拆出，纯搬移无逻辑改动）。
///
/// 为什么单独一个文件：它是设置页里**唯一自成闭环的子系统**——
/// 有自己的坐标系（`PenPick*` 一整套常量）、自己的命中测试、自己的键盘处理、
/// 自己的位图缓存。原来和「上带动作按钮 / 粗细预览 / 设置行 / 语言下拉」
/// 挤在同一个 2572 行的文件里，改任何一边都要先翻过整段取色板。
///
/// 交互参考：Figma 色板（HSV + Hex）、Windows 画图取色器（吸管），
/// 以及用户 2026-09 定的"左边 HSV / 右边常用色"两栏布局。
/// 荧光笔多一段浓度滑条（普通笔没有），这是产品差异点。
/// </summary>
public sealed partial class FullUi
{
    private const float PenPickSv = 120f;
    private const float PenPickHue = 18f;
    private const float PenPickPad = 10f;
    private const float PenPickGap = 8f;
    private const float PenPickLeftW = PenPickSv + PenPickGap + PenPickHue; // 146：吸管右沿和彩虹带右沿对齐
    private const float PenPickColGap = 12f;
    private const float PenPickCell = 18f;
    private const float PenPickCellGap = 4f;
    private const int PenPickCols = 8;
    private const float PenPickRightW = PenPickCols * PenPickCell + (PenPickCols - 1) * PenPickCellGap; // 172
    private const float PenPickCardW = PenPickPad * 2 + PenPickLeftW + PenPickColGap + PenPickRightW;    // 350
    private const float PenPickRightX = PenPickPad + PenPickLeftW + PenPickColGap;
    private const float PenPickGridY = PenPickPad + 18f;

    /// <summary>笔 5 行 40 色；荧光笔 3 行 24 色（只要亮色）。</summary>
    private int PickerCommonRows => _pickerHighlighter ? 3 : 5;
    private float PickerCardH => _pickerHighlighter ? 204f : 196f;
    private float PickerRecentHeaderY
        => PenPickGridY + PickerCommonRows * (PenPickCell + PenPickCellGap) + 10f;
    private float PickerRecentY => PickerRecentHeaderY + 16f;
    /// <summary>荧光笔：浓度滑条在左栏（预览/吸管下面）；预览条在右栏底部。</summary>
    private const float PenPickOpacityHeaderY = 168f;
    private const float PenPickOpacityTrackY = 182f;
    private float PickerPreviewY => PickerCardH - PenPickPad - 20f;

    private static Color4 C(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f, 1f);

    /// <summary>
    /// 取色板右栏的 40 个固定常用色（5 行 × 8 列）。**第一行 = 现在色带上的 8 个默认色**，
    /// 既能当常用色，也能当“误改后手动恢复”的入口；后 4 行按课堂用途分组。
    /// </summary>
    private static readonly (string Name, Color4 Color)[] PenPickerCommon =
    {
        Tokens.Palette[0], Tokens.Palette[1], Tokens.Palette[2], Tokens.Palette[3],
        Tokens.Palette[4], Tokens.Palette[5], Tokens.Palette[6], Tokens.Palette[7],

        // 批改 / 强调
        ("亮红", C(0xFF, 0x3B, 0x30)), ("朱红", C(0xFF, 0x45, 0x00)),
        ("珊瑚", C(0xFF, 0x6B, 0x6B)), ("玫红", C(0xFF, 0x2D, 0x55)),
        ("品红", C(0xE9, 0x1E, 0x63)), ("亮橙", C(0xFF, 0x7A, 0x00)),
        ("琥珀", C(0xFF, 0xB3, 0x00)), ("金", C(0xFF, 0xD5, 0x4F)),

        // 公式 / 理科
        ("纯蓝", C(0x00, 0x66, 0xFF)), ("天蓝", C(0x38, 0xBD, 0xF8)),
        ("青", C(0x06, 0xB6, 0xD4)), ("蓝绿", C(0x0D, 0x94, 0x88)),
        ("亮绿", C(0x22, 0xC5, 0x5E)), ("薄荷", C(0x34, 0xD3, 0x99)),
        ("靛蓝", C(0x4F, 0x46, 0xE5)), ("紫罗兰", C(0x7C, 0x3A, 0xED)),

        // 结构 / 中性
        ("深灰", C(0x37, 0x41, 0x51)), ("中灰", C(0x6B, 0x72, 0x80)),
        ("浅灰", C(0x9C, 0xA3, 0xAF)), ("银灰", C(0xD1, 0xD5, 0xDB)),
        ("深蓝", C(0x1E, 0x3A, 0x8A)), ("石板", C(0x47, 0x55, 0x69)),
        ("棕", C(0x92, 0x40, 0x0E)), ("橄榄", C(0x4D, 0x7C, 0x0F)),

        // 暗板 / 浅色
        ("奶油", C(0xFF, 0xF8, 0xE7)), ("浅黄", C(0xFF, 0xF5, 0x9D)),
        ("浅橙", C(0xFD, 0xBA, 0x74)), ("浅绿", C(0x86, 0xEF, 0xAC)),
        ("浅青", C(0x67, 0xE8, 0xF9)), ("浅蓝", C(0x93, 0xC5, 0xFD)),
        ("薰衣草", C(0xC4, 0xB5, 0xFD)), ("浅粉", C(0xF9, 0xA8, 0xD4)),
    };

    /// <summary>
    /// 荧光笔取色板的 24 个固定亮色（3 行 × 8 列）。第一行 = 现有 5 个荧光色 + 3 个常用亮色；
    /// 不放黑/深灰/深棕/藏青——它们加 alpha 后会变成脏灰/脏棕。
    /// </summary>
    private static readonly (string Name, Color4 Color)[] HighlighterPickerCommon =
    {
        Tokens.HighlighterPalette[0], Tokens.HighlighterPalette[1], Tokens.HighlighterPalette[2],
        Tokens.HighlighterPalette[3], Tokens.HighlighterPalette[4],
        ("荧光紫", C(0xC7, 0x7D, 0xFF)), ("荧光蓝", C(0x7C, 0xC7, 0xFF)),
        ("浅黄", C(0xFF, 0xF5, 0x9D)),

        ("浅绿", C(0xB9, 0xF6, 0xCA)), ("浅青", C(0xB2, 0xEB, 0xF2)),
        ("浅蓝", C(0xBB, 0xDE, 0xFB)), ("浅紫", C(0xD1, 0xC4, 0xE9)),
        ("浅粉", C(0xF8, 0xBB, 0xD0)), ("桃", C(0xFF, 0xCC, 0xBC)),
        ("金", C(0xFF, 0xE0, 0x82)), ("柠檬", C(0xF0, 0xF4, 0xC3)),

        ("珊瑚", C(0xFF, 0xAB, 0x91)), ("玫红", C(0xF4, 0x8F, 0xB1)),
        ("青绿", C(0x80, 0xCB, 0xC4)), ("湖蓝", C(0x81, 0xD4, 0xFA)),
        ("薰衣草", C(0xB3, 0x9D, 0xDB)), ("薄荷", C(0xA7, 0xFF, 0xEB)),
        ("杏", C(0xFF, 0xE0, 0xB2)), ("草绿", C(0xC5, 0xE1, 0xA5)),
    };

    private (string Name, Color4 Color)[] PickerCommon =>
        _pickerHighlighter ? HighlighterPickerCommon : PenPickerCommon;
    private int PickerCommonCount => PickerCommon.Length;
    private Color4 PickerCommonColor(int i) => PickerCommon[i].Color;

    private int PenPickerBandPos()
    {
        var idx = SwatchIdx;
        for (int i = 0; i < idx.Length; i++) if (idx[i] == _penPickerSlot) return i;
        return -1;
    }

    private void OpenPenColorPicker(int slot) => OpenColorPicker(slot, highlighter: false);
    private void OpenHighlighterColorPicker(int slot) => OpenColorPicker(slot, highlighter: true);
    private void OpenTextColorPicker(int slot) => OpenColorPicker(slot, highlighter: false, text: true);
    private void OpenLaserColorPicker(int slot) => OpenColorPicker(slot, highlighter: false, laser: true);

    private void OpenColorPicker(int slot, bool highlighter, bool text = false, bool laser = false)
    {
        if (_hexEditing) CancelHexEdit();
        if (_textFontMenuOpen) CloseTextFontMenu();
        _pickerReturnAfterPick = false;
        _pickerReturnArmed = false;
        _pickerReturnLaser = false;
        var st = _host.State;
        Color4 c;
        if (text)
        {
            c = st.TextColor;
        }
        else if (highlighter)
        {
            var colors = st.HighlighterSwatchColors;
            c = colors != null && slot >= 0 && slot < colors.Length
                ? colors[slot] : Tokens.HighlighterPalette[0].Color;
        }
        else if (laser)
        {
            var colors = st.LaserSwatchColors;
            c = colors != null && slot >= 0 && slot < colors.Length
                ? colors[slot] : Tokens.Palette[0].Color;
        }
        else
        {
            var colors = st.PenSwatchColors;
            c = colors != null && slot >= 0 && slot < colors.Length
                ? colors[slot] : Tokens.Palette[0].Color;
        }
        _pickerHighlighter = highlighter;
        _pickerLaser = laser;
        _pickerText = text;
        _penPickerSlot = slot;
        (_penPickH, _penPickS, _penPickV) = Hsv.FromRgb(c);
        _penPickDragging = false;
        _penPickOpacityDragging = false;
        _hexEditing = false;
        _hexBuffer = "";
        _hexSelectAll = false;
        _penPickerDismissUp = false;
        _penPickerOpen = true;
        // 打开 = 新的一次交互：上一次按下的残留一律清掉，免得抬起时被当成"点某格"。
        _press = -1;
        _pressId = 0;
        _dragging = false;
        _sliderDragging = false;
        CancelTipHold();
        HideTip();
        // 锁住贴边隐藏（见 UpdatePeek）：**原地冻结**在这一刻的露头进度，
        // 工具条和色板都不再动。不钉到 1 是怕老师正好在半收合时点开，
        // 面板"啪"地弹回全展开——那也是看得见的跳。
        _peek.Jump(_peek.Value);
        _peekPendingCollapse = false;
        _leftAtMs = _host.NowMs;
        _frameShiftValid = false;
        Invalidate();
    }

    private void ClosePenColorPicker(bool consumeUp = false)
    {
        if (!_penPickerOpen) return;
        if (_hexEditing) CancelHexEdit();
        _penPickOpacityDragging = false;
        _penPickerOpen = false;
        _penPickDragging = false;
        _penPickerDismissUp = consumeUp;   // 关掉它的这一下，抬起也归它
        _press = -1;
        _dragging = false;
        _leftAtMs = _host.NowMs;
        _frameShiftValid = false;
        Invalidate();
    }

    private RectF PenPickerRect()
    {
        var band = BandRect();
        // 2026-12-09：笔 / 荧光笔的属性卡片开着时，取色板贴**卡片**放。还贴那条 10px 色线的话，
        // 取色板正好落在卡片底下（卡片后画、把它整个盖住），看起来像"点了没反应"。
        // 2026-12-10：文本卡片同理（编辑框打开时卡片已收，编辑态也没有底部色带）。
        bool onCard = ActiveCardOpen && _host != null
                      && _host.State.Tool is Tool.Pen or Tool.Highlighter or Tool.Text or Tool.Laser;
        var card = onCard ? CardRect() : band;
        int pos = PenPickerBandPos();
        int cardSlot = _penPickerSlot;
        var anchor = onCard && cardSlot >= 0 && cardSlot < CardSwatchCount
            ? CardSwatchRect(cardSlot)
            : pos >= 0 ? SwatchRect(pos) : card;
        // **局部坐标**（RenderShifted 会整体平移 Shift）。夹取也要按"局部坐标系里的
        // 屏幕"来夹：色板打开时贴边位移被冻结，Shift 可能不是 0；直接拿 _screen
        // 夹局部坐标会错一块（画出来跑到屏幕外/脏区对不上）。
        var shift = Shift();
        float minX = _screen.MinX - shift.X, maxX = _screen.MaxX - shift.X;
        float minY = _screen.MinY - shift.Y, maxY = _screen.MaxY - shift.Y;
        float x = (anchor.MinX + anchor.MaxX - PenPickCardW) * 0.5f;
        float y = BandAbove()
            ? card.MinY - PenPickGap - PickerCardH
            : card.MaxY + PenPickGap;
        x = Math.Clamp(x, minX + 8f, MathF.Max(minX + 8f, maxX - 8f - PenPickCardW));
        y = Math.Clamp(y, minY + 8f, MathF.Max(minY + 8f, maxY - 8f - PickerCardH));
        if (onCard)
        {
            // 卡片被拖到屏幕上方时，"放它上面"会把取色板夹到卡片上——卡片后画，
            // 就把取色板整个盖住了。这时改放卡片右侧/左侧，保证两者永不重叠。
            bool overlaps = x < card.MaxX && x + PenPickCardW > card.MinX
                         && y < card.MaxY && y + PickerCardH > card.MinY;
            if (overlaps)
            {
                float side = card.MaxX + PenPickGap;
                if (side + PenPickCardW <= maxX - 8f) x = side;
                else
                {
                    side = card.MinX - PenPickGap - PenPickCardW;
                    if (side >= minX + 8f) x = side;
                }
                y = Math.Clamp(card.MinY, minY + 8f,
                               MathF.Max(minY + 8f, maxY - 8f - PickerCardH));
            }
        }
        return new RectF { MinX = x, MinY = y, MaxX = x + PenPickCardW, MaxY = y + PickerCardH };
    }

    private RectF PenPickerSvRect()
    {
        var p = PenPickerRect();
        return new RectF
        {
            MinX = p.MinX + PenPickPad, MinY = p.MinY + PenPickPad,
            MaxX = p.MinX + PenPickPad + PenPickSv, MaxY = p.MinY + PenPickPad + PenPickSv,
        };
    }

    private RectF PenPickerHueRect()
    {
        var sv = PenPickerSvRect();
        return new RectF
        {
            MinX = sv.MaxX + PenPickGap, MinY = sv.MinY,
            MaxX = sv.MaxX + PenPickGap + PenPickHue, MaxY = sv.MaxY,
        };
    }

    private RectF PenPickerPreviewRect()
    {
        var p = PenPickerRect();
        float y = PenPickerSvRect().MaxY + PenPickGap;
        return new RectF { MinX = p.MinX + PenPickPad, MinY = y, MaxX = p.MinX + PenPickPad + 26f, MaxY = y + 26f };
    }

    private RectF PenPickerEyeRect()
    {
        var p = PenPickerRect();
        float y = PenPickerPreviewRect().MinY;
        float right = p.MinX + PenPickPad + PenPickLeftW;
        return new RectF { MinX = right - 44f, MinY = y, MaxX = right, MaxY = y + 26f };
    }

    private RectF PenPickerCommonRect(int index)
    {
        var p = PenPickerRect();
        int row = index / PenPickCols, col = index % PenPickCols;
        float x = p.MinX + PenPickRightX + col * (PenPickCell + PenPickCellGap);
        float y = p.MinY + PenPickGridY + row * (PenPickCell + PenPickCellGap);
        return new RectF { MinX = x, MinY = y, MaxX = x + PenPickCell, MaxY = y + PenPickCell };
    }

    private int PenPickerCommonHit(float x, float y)
    {
        for (int i = 0; i < PickerCommonCount; i++)
            if (PenPickerCommonRect(i).Contains(x, y)) return i;
        return -1;
    }

    private RectF PenPickerRecentRect(int i)
    {
        var p = PenPickerRect();
        float x = p.MinX + PenPickRightX + i * (PenPickCell + PenPickCellGap);
        float y = p.MinY + PickerRecentY;
        return new RectF { MinX = x, MinY = y, MaxX = x + PenPickCell, MaxY = y + PenPickCell };
    }

    /// <summary>色值文本的可点/可编辑区域（预览色块和吸管之间）。</summary>
    private RectF PenPickerHexRect()
    {
        var prev = PenPickerPreviewRect();
        var eye = PenPickerEyeRect();
        return new RectF
        {
            MinX = prev.MaxX + 4f, MinY = prev.MinY + 2f,
            MaxX = eye.MinX - 4f, MaxY = prev.MaxY - 2f,
        };
    }

    /// <summary>荧光笔浓度滑条（左栏，预览/吸管下面）。</summary>
    private RectF PenPickerOpacityTrackRect()
    {
        var p = PenPickerRect();
        float x = p.MinX + PenPickPad;
        float y = p.MinY + PenPickOpacityTrackY;
        return new RectF { MinX = x, MinY = y, MaxX = x + PenPickLeftW, MaxY = y + 16f };
    }

    private int PenPickerOpacityLevelAt(float x)
    {
        var r = PenPickerOpacityTrackRect();
        float left = r.MinX + 6f, right = r.MaxX - 6f;
        float t = Math.Clamp((x - left) / MathF.Max(1f, right - left), 0f, 1f);
        return (int)MathF.Round(t * 4f);
    }

    private void SetPenPickFromPoint(float x, float y, bool hue)
    {
        var sv = PenPickerSvRect();
        var hr = PenPickerHueRect();
        if (hue)
        {
            _penPickH = Math.Clamp((y - hr.MinY) / MathF.Max(1f, hr.MaxY - hr.MinY), 0f, 1f);
        }
        else
        {
            _penPickS = Math.Clamp((x - sv.MinX) / MathF.Max(1f, sv.MaxX - sv.MinX), 0f, 1f);
            _penPickV = 1f - Math.Clamp((y - sv.MinY) / MathF.Max(1f, sv.MaxY - sv.MinY), 0f, 1f);
        }
        Invalidate();
    }

    /// <summary>取色板打开时，按一下先于工具带处理；返回 true 表示这一下已消费。</summary>
    private bool PenPickerPointerDown(float x, float y)
    {
        if (!_penPickerOpen) return false;
        int slot = _penPickerSlot;
        bool inHex = PenPickerHexRect().Contains(x, y);
        if (_hexEditing && !inHex) CommitHexEdit();
        if (inHex)
        {
            if (_hexEditing) CommitHexEdit();
            else BeginHexEdit();
            return true;
        }

        if (!_pickerText && PenPickerEyeRect().Contains(x, y))
        {
            // 从取色板里点吸管：取完（或 Esc 取消）把取色板放回来，老师可以接着调浓淡/换色。
            _pickerReturnAfterPick = true;
            _pickerReturnArmed = true;
            _pickerReturnSlot = slot;
            _pickerReturnHighlighter = _pickerHighlighter;
            _pickerReturnLaser = _pickerLaser;
            ClosePenColorPicker();
            if (_pickerLaser) _host.Commands.BeginLaserColorPick(slot);
            else _host.Commands.BeginScreenColorPickAt(slot);
            return true;
        }

        var recent = _pickerHighlighter
            ? _host.State.RecentHighlighterColors
            : _host.State.RecentPenColors;
        int n = Math.Min(recent?.Length ?? 0, 8);
        for (int i = 0; i < n; i++)
        {
            if (!PenPickerRecentRect(i).Contains(x, y)) continue;
            if (_pickerText)
                _host.Commands.SetTextColor(recent[i]);
            else if (_pickerHighlighter)
                _host.Commands.SetHighlighterSwatchColor(slot, recent[i], rememberRecent: true, normalize: false);
            else if (_pickerLaser)
                _host.Commands.SetLaserSwatchColor(slot, recent[i], rememberRecent: true);
            else
                _host.Commands.SetPenSwatchColor(slot, recent[i], rememberRecent: true);
            ClosePenColorPicker(consumeUp: true);
            return true;
        }

        int common = PenPickerCommonHit(x, y);
        if (common >= 0)
        {
            // 固定常用色：只改色位，不写“最近使用”（它本来就在常用色里）。
            if (_pickerText)
                _host.Commands.SetTextColor(PickerCommonColor(common));
            else if (_pickerHighlighter)
                _host.Commands.SetHighlighterSwatchColor(
                    slot, PickerCommonColor(common), rememberRecent: false, normalize: false);
            else if (_pickerLaser)
                _host.Commands.SetLaserSwatchColor(slot, PickerCommonColor(common), rememberRecent: false);
            else
                _host.Commands.SetPenSwatchColor(slot, PickerCommonColor(common), rememberRecent: false);
            ClosePenColorPicker(consumeUp: true);
            return true;
        }

        if (_pickerHighlighter)
        {
            var track = PenPickerOpacityTrackRect();
            var hit = new RectF
            {
                MinX = track.MinX - 6f, MinY = track.MinY - 8f,
                MaxX = track.MaxX + 6f, MaxY = track.MaxY + 8f,
            };
            if (hit.Contains(x, y))
            {
                _penPickOpacityDragging = true;
                _host.Commands.SetHighlighterOpacity(slot, PenPickerOpacityLevelAt(x));
                return true;
            }
        }

        if (PenPickerSvRect().Contains(x, y))
        {
            _penPickDragging = true;
            _penPickOnHue = false;
            SetPenPickFromPoint(x, y, false);
            return true;
        }
        if (PenPickerHueRect().Contains(x, y))
        {
            _penPickDragging = true;
            _penPickOnHue = true;
            SetPenPickFromPoint(x, y, true);
            return true;
        }
        if (PenPickerRect().Contains(x, y)) return true;   // 卡片空白：吃掉，不关

        // ---- 卡片外：先看是不是色片，再关 ----
        //
        // 点色片 = 选中那个色位并关（吃掉这一次按下与抬起）；
        // 点其余位置 = 只关取色板，**不吞这一下**（返回 false），让卡片 / 主条 / 画布接手——
        // 打开调色板后直接落笔的第一笔不会再被关闭点击吃掉。
        return PenPickerOutsideDown(x, y);
    }

    /// <summary>
    /// 取色板外的按下。**卡片模式**下色片在卡片里（色带只剩一条线），
    /// 按卡片那 8 格判；其余工具仍按色带色片判。返回 true = 被取色板吃掉。
    /// </summary>
    private bool PenPickerOutsideDown(float x, float y)
    {
        int slot = _penPickerSlot;
        if (ActiveCardOpen && _host != null
            && _host.State.Tool is Tool.Pen or Tool.Highlighter or Tool.Text or Tool.Laser)
        {
            int ci = CardSwatchHit(x, y);
            if (ci >= 0)
            {
                if (ci != slot)
                {
                    if (_pickerHighlighter) _host.Commands.SelectHighlighterSwatch(ci);
                    else if (_pickerText) _host.Commands.SelectTextSwatch(ci);
                    else if (_pickerLaser) _host.Commands.SelectLaserSwatch(ci);
                    else _host.Commands.SelectPenSwatch(ci);
                }
                ClosePenColorPicker(consumeUp: true);
                return true;
            }
            // 点在取色板外、但不在卡片色片上：**只关取色板，不吞这一下**——
            // 这一下继续给卡片（标题拖动 / 关闭 / 粗细…）、主条或画布（直接落第一笔）。
            ClosePenColorPicker();
            return false;
        }

        int sw = HitSwatch(x, y);
        if (sw >= 0)
        {
            if (_pickerText)
            {
                if (!SameColor(_host.State.TextColor, SwatchColor(sw)))
                    _host.Commands.SetTextColor(SwatchColor(sw));
            }
            else
            {
                int hitSlot = SwatchIdx[sw];
                if (hitSlot != slot)
                {
                    if (_pickerHighlighter) _host.Commands.SelectHighlighterSwatch(hitSlot);
                    else if (_pickerLaser) _host.Commands.SelectLaserSwatch(hitSlot);
                    else _host.Commands.SelectPenSwatch(hitSlot);
                }
            }
            ClosePenColorPicker(consumeUp: true);
            return true;
        }
        // 普通色带下点色板外同理：关闭并把这一下还给底层（通常直接落笔）。
        ClosePenColorPicker();
        return false;
    }

    private bool PenPickerPointerMove(float x, float y)
    {
        if (!_penPickerOpen) return false;
        if (_penPickOpacityDragging)
        {
            _host.Commands.SetHighlighterOpacity(_penPickerSlot, PenPickerOpacityLevelAt(x));
            return true;
        }
        if (!_penPickDragging) return false;
        SetPenPickFromPoint(x, y, _penPickOnHue);
        return true;
    }

    private bool PenPickerPointerUp()
    {
        if (!_penPickerOpen) return false;
        if (_penPickOpacityDragging)
        {
            _penPickOpacityDragging = false;
            return true;
        }
        if (!_penPickDragging) return false;
        _penPickDragging = false;
        var c = Hsv.ToRgb(_penPickH, _penPickS, _penPickV);
        if (_pickerText)
            _host.Commands.SetTextColor(c);
        else if (_pickerHighlighter)
            _host.Commands.SetHighlighterSwatchColor(_penPickerSlot, c, rememberRecent: true, normalize: true);
        else if (_pickerLaser)
            _host.Commands.SetLaserSwatchColor(_penPickerSlot, c, rememberRecent: true);
        else
            _host.Commands.SetPenSwatchColor(_penPickerSlot, c, rememberRecent: true);
        return true;
    }

    private Color4 PickerShownColor()
    {
        var picked = Hsv.ToRgb(_penPickH, _penPickS, _penPickV);
        return _pickerHighlighter ? InkPalette.HighlighterBase(picked) : picked;
    }

    /// <summary>进入色值编辑：当前值全选，第一次输入直接替换。</summary>
    private void BeginHexEdit()
    {
        _hexEditing = true;
        _hexBuffer = Hex(PickerShownColor()).TrimStart('#');
        _hexSelectAll = true;
        _hexKeyboardWasOn = _host.State.KeyboardMode;
        if (!_hexKeyboardWasOn) _host.Commands.SetKeyboardMode(true);
        Invalidate();
    }

    private void CommitHexEdit() => FinishHexEdit(apply: true);
    private void CancelHexEdit() => FinishHexEdit(apply: false);

    private void FinishHexEdit(bool apply)
    {
        if (!_hexEditing) return;
        string buffer = _hexBuffer;
        _hexEditing = false;
        _hexBuffer = "";
        _hexSelectAll = false;
        bool restoreKeyboard = !_hexKeyboardWasOn;
        _hexKeyboardWasOn = false;
        if (restoreKeyboard) _host.Commands.SetKeyboardMode(false);

        if (apply)
        {
            var c = ParseHex(buffer);
            if (c.HasValue)
            {
                var baseColor = _pickerHighlighter ? InkPalette.HighlighterBase(c.Value) : c.Value;
                if (_pickerText)
                    _host.Commands.SetTextColor(baseColor);
                else if (_pickerHighlighter)
                    _host.Commands.SetHighlighterSwatchColor(
                        _penPickerSlot, baseColor, rememberRecent: true, normalize: false);
                else if (_pickerLaser)
                    _host.Commands.SetLaserSwatchColor(_penPickerSlot, baseColor, rememberRecent: true);
                else
                    _host.Commands.SetPenSwatchColor(_penPickerSlot, baseColor, rememberRecent: true);
                (_penPickH, _penPickS, _penPickV) = Hsv.FromRgb(baseColor);
            }
        }
        Invalidate();
    }

    private static Color4? ParseHex(string text)
    {
        string s = (text ?? "").Trim().TrimStart('#').ToUpperInvariant();
        if (s.Length == 3)
            s = new string(new[] { s[0], s[0], s[1], s[1], s[2], s[2] });
        if (s.Length != 6
            || !int.TryParse(s, System.Globalization.NumberStyles.HexNumber,
                             System.Globalization.CultureInfo.InvariantCulture, out int v))
            return null;
        return new Color4(((v >> 16) & 0xFF) / 255f, ((v >> 8) & 0xFF) / 255f, (v & 0xFF) / 255f, 1f);
    }

    /// <summary>取色板色值输入框：只吃十六进制需要的键；编辑期间按键不落到画布/热键。</summary>
    public bool KeyboardTextEditing => _hexEditing;

    public bool HandlePickerKey(int vk, bool ctrl)
    {
        if (_textFontMenuOpen)
        {
            if (vk == 0x1B /*Esc*/) CloseTextFontMenu();
            return true;
        }
        if (!_penPickerOpen) return false;

        // Ctrl+V：色值可以直接粘进来（剪贴板里带不带 # 都行）。
        if (ctrl && vk == 0x56 /*V*/)
        {
            string text = _host.GetClipboardText();
            string hex = FilterHex(text);
            if (hex.Length >= 3)
            {
                if (!_hexEditing) BeginHexEdit();
                _hexBuffer = hex.Length > 6 ? hex[..6] : hex;
                _hexSelectAll = false;
                Invalidate();
                return true;
            }
            return true;
        }

        if (!_hexEditing)
        {
            if (vk == 0x1B /*Esc*/) { ClosePenColorPicker(); return true; }
            return false;
        }

        if (vk == 0x1B /*Esc*/) { CancelHexEdit(); return true; }
        if (vk == 0x0D || vk == 0x0A /*Enter*/) { CommitHexEdit(); return true; }
        if (vk == 0x08 /*Backspace*/)
        {
            if (_hexSelectAll) { _hexBuffer = ""; _hexSelectAll = false; }
            else if (_hexBuffer.Length > 0) _hexBuffer = _hexBuffer[..^1];
            Invalidate();
            return true;
        }

        int digit = vk switch
        {
            >= 0x30 and <= 0x39 => vk - 0x30,          // 0-9
            >= 0x41 and <= 0x46 => vk - 0x41 + 10,     // A-F
            >= 0x60 and <= 0x69 => vk - 0x60,          // 小键盘 0-9
            _ => -1,
        };
        if (digit >= 0)
        {
            if (_hexSelectAll) { _hexBuffer = ""; _hexSelectAll = false; }
            if (_hexBuffer.Length < 6) _hexBuffer += digit.ToString("X");
            Invalidate();
            return true;
        }
        return true;   // 编辑期间吞掉其它键，避免 Ctrl+P 之类把工具切走
    }

    private static string FilterHex(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        Span<char> buf = stackalloc char[Math.Min(6, text.Length)];
        int n = 0;
        foreach (char ch in text)
        {
            int d = ch switch
            {
                >= '0' and <= '9' => ch - '0',
                >= 'a' and <= 'f' => ch - 'a' + 10,
                >= 'A' and <= 'F' => ch - 'A' + 10,
                _ => -1,
            };
            if (d < 0) continue;
            if (n >= 6) break;
            buf[n++] = "0123456789ABCDEF"[d];
        }
        return new string(buf[..n]);
    }

    private static string Hex(Color4 c)
    {
        int r = Math.Clamp((int)MathF.Round(c.R * 255f), 0, 255);
        int g = Math.Clamp((int)MathF.Round(c.G * 255f), 0, 255);
        int b = Math.Clamp((int)MathF.Round(c.B * 255f), 0, 255);
        return $"#{r:X2}{g:X2}{b:X2}";
    }
}
