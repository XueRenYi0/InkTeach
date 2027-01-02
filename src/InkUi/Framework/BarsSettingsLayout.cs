// [职责] 设置 → 「四个条」：侧边翻页条 / 底部翻页条 / 放大条 / 批注栏一条一张卡片的纯几何（无 D2D / 无窗口依赖）。
// [入口] BarsSettingsLayout.Compute；绘制 / 命中 / 自检都读同一份 BarsSettingsGeometry。
// [读写状态] 无。开关、大小、不透明度的值每帧从 UiState.Bars 现读，不进几何。
// [测试] --unittest BarsSettings

using InkEngine;

namespace InkUi;

/// <summary>卡片里能点的东西。命中码 = 段基址 + 条 × <see cref="BarsSettingsLayout.CodesPerBar"/> + 这个值。</summary>
internal enum BarPart
{
    /// <summary>开关；侧边翻页条有左右两个，左边是这个、右边是 <see cref="Switch2"/>。</summary>
    Switch, Switch2, Smaller, Bigger, Fainter, Solider, Horizontal, Vertical, Reset,
}

/// <summary>一个条的卡片。没有的控件留空矩形（侧边条没有横竖、其余三条没有第二个开关）。</summary>
internal sealed class BarCardGeometry
{
    public UiRect Card, Title, Note, ScaleLabel, ScaleValue, OpacityLabel, OpacityValue, DirTrack;
    public readonly UiRect[] SwitchLabels = new UiRect[2];
    public readonly UiRect[] Parts = new UiRect[BarsSettingsLayout.CodesPerBar];
    public UiRect this[BarPart p] => Parts[(int)p];
}

internal sealed class BarsSettingsGeometry
{
    public float Left, Width, Top, ContentHeight;
    public UiRect LockLabel, LockSwitch, Hint;
    public readonly BarCardGeometry[] Cards = new BarCardGeometry[4];
}

/// <summary>
/// 2027-01-01 学校反馈："四个条分组明确、一一对应""取消重复的位置设置和横竖放置"。
/// 四张卡片的控件、次序、位置完全一样：会调一条就会调四条；位置不放按钮，直接在屏幕上拖。
/// </summary>
internal static class BarsSettingsLayout
{
    public const int CodesPerBar = 9;
    public const float HintH = 46f, CardGap = 8f, PadX = 12f, PadY = 8f;
    public const float HeadH = 30f, RowH = 34f, BottomPad = 8f;
    public const float SwitchW = 44f, SwitchH = 26f, SideLabelW = 24f;
    private const float Button = 28f, ValueW = 42f, StepperW = 152f, StepperGap = 12f;
    private const float SegW = 116f, SegH = 28f, SegInset = 3f, ResetW = 96f, MinNoteW = 90f;
    /// <summary>大小 / 不透明度 / 恢复默认排得进一行的最小内宽；常见屏幕都够，四张卡不用滚就看全。</summary>
    public const float OneRowW = StepperW * 2f + StepperGap + 8f + ResetW;

    /// <summary>卡片从上到下的次序。</summary>
    public static readonly BarKind[] Order = { BarKind.Side, BarKind.Page, BarKind.Zoom, BarKind.Main };
    public static readonly string[] DirectionLabels = { "横放", "竖放" };

    public static string Title(BarKind k) => k switch
    {
        BarKind.Side => "侧边翻页条", BarKind.Page => "底部翻页条", BarKind.Zoom => "放大条", _ => "批注栏",
    };

    public static string Note(BarKind k) => k switch
    {
        BarKind.Side => "屏幕左右两边", BarKind.Page => "上一页 / 页码 / 下一页",
        BarKind.Zoom => "缩小 / 百分比 / 放大", _ => "画笔、橡皮那一条",
    };

    public static BarsSettingsGeometry Compute(float left, float width, float top)
    {
        var g = new BarsSettingsGeometry { Left = left, Width = width, Top = top };
        g.LockSwitch = UiRect.FromXYWH(left + width - PadX - SwitchW, top + (24f - SwitchH) * 0.5f + 2f, SwitchW, SwitchH);
        g.LockLabel = UiRect.FromXYWH(left + PadX, top, MathF.Max(1f, g.LockSwitch.MinX - 10f - (left + PadX)), 24f);
        g.Hint = UiRect.FromXYWH(left + PadX, top + 24f, MathF.Max(1f, g.LockSwitch.MinX - 10f - (left + PadX)), HintH - 24f);
        bool oneRow = width - PadX * 2f >= OneRowW;
        float cardH = PadY * 2f + HeadH + RowH * (oneRow ? 1f : 2f);
        float y = top + HintH;
        foreach (var k in Order)
        {
            g.Cards[(int)k] = Card(k, left, y, width, cardH, oneRow);
            y += cardH + CardGap;
        }
        g.ContentHeight = y - CardGap - top + BottomPad;
        return g;
    }

    private static BarCardGeometry Card(BarKind kind, float left, float top, float width, float height, bool oneRow)
    {
        var c = new BarCardGeometry { Card = UiRect.FromXYWH(left, top, width, height) };
        float x = left + PadX, w = width - PadX * 2f, y = top + PadY;

        float right = x + w, swY = y + (HeadH - SwitchH) * 0.5f;
        if (kind == BarKind.Side)
        {
            c.Parts[(int)BarPart.Switch2] = UiRect.FromXYWH(right - SwitchW, swY, SwitchW, SwitchH);
            c.SwitchLabels[1] = UiRect.FromXYWH(right - SwitchW - SideLabelW, y, SideLabelW, HeadH);
            right -= SwitchW + SideLabelW + 14f;
            c.Parts[(int)BarPart.Switch] = UiRect.FromXYWH(right - SwitchW, swY, SwitchW, SwitchH);
            c.SwitchLabels[0] = UiRect.FromXYWH(right - SwitchW - SideLabelW, y, SideLabelW, HeadH);
            right -= SwitchW + SideLabelW;
        }
        else
        {
            c.Parts[(int)BarPart.Switch] = UiRect.FromXYWH(right - SwitchW, swY, SwitchW, SwitchH);
            right -= SwitchW + 12f;
            var track = c.DirTrack = UiRect.FromXYWH(right - SegW, y + (HeadH - SegH) * 0.5f, SegW, SegH);
            float btn = (SegW - SegInset * 2f - 2f) * 0.5f, btnY = track.MinY + 2f, btnH = SegH - 4f;
            c.Parts[(int)BarPart.Horizontal] = UiRect.FromXYWH(track.MinX + SegInset, btnY, btn, btnH);
            c.Parts[(int)BarPart.Vertical] = UiRect.FromXYWH(track.MinX + SegInset + btn + 2f, btnY, btn, btnH);
            right -= SegW;
        }
        float textW = MathF.Max(1f, right - 10f - x), titleW = MathF.Min(96f, textW);
        c.Title = UiRect.FromXYWH(x, y, titleW, HeadH);
        if (textW - titleW >= MinNoteW) c.Note = UiRect.FromXYWH(x + titleW, y, textW - titleW, HeadH);

        y += HeadH;
        float step = MathF.Min(StepperW, (w - StepperGap) * 0.5f);
        (c.ScaleLabel, c.Parts[(int)BarPart.Smaller], c.ScaleValue, c.Parts[(int)BarPart.Bigger]) = Stepper(x, y, step);
        (c.OpacityLabel, c.Parts[(int)BarPart.Fainter], c.OpacityValue, c.Parts[(int)BarPart.Solider])
            = Stepper(x + step + StepperGap, y, step);
        if (!oneRow) y += RowH;
        c.Parts[(int)BarPart.Reset] = UiRect.FromXYWH(x + w - ResetW, y + (RowH - Button) * 0.5f, ResetW, Button);
        return c;
    }

    /// <summary>「名字 － 数值 ＋」：名字吃剩下的宽，两个按钮和数值定宽，四张卡上下对齐。</summary>
    private static (UiRect Label, UiRect Down, UiRect Value, UiRect Up) Stepper(float x, float y, float w)
    {
        float top = y + (RowH - Button) * 0.5f, up = x + w - Button, value = up - ValueW, down = value - Button;
        return (UiRect.FromXYWH(x, y, MathF.Max(1f, down - x - 2f), RowH), UiRect.FromXYWH(down, top, Button, Button),
            UiRect.FromXYWH(value, y, ValueW, RowH), UiRect.FromXYWH(up, top, Button, Button));
    }

    /// <summary>点在哪张卡的哪个控件上；没点中返回 -1，点中返回 条 × CodesPerBar + 控件。</summary>
    public static int HitAt(BarsSettingsGeometry g, float x, float y)
    {
        for (int k = 0; k < g.Cards.Length; k++)
            for (int p = 0; p < CodesPerBar; p++)
                if (!g.Cards[k].Parts[p].IsEmpty && g.Cards[k].Parts[p].Contains(x, y)) return k * CodesPerBar + p;
        return -1;
    }

    /// <summary>点没点中顶部的「上课时锁定条位置」那一行（文字或开关都算）。</summary>
    public static bool LockHitAt(BarsSettingsGeometry g, float x, float y)
        => (!g.LockSwitch.IsEmpty && g.LockSwitch.Contains(x, y))
           || (!g.LockLabel.IsEmpty && g.LockLabel.Contains(x, y));
}
