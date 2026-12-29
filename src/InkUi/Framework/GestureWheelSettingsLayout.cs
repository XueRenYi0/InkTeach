// [职责] 「设置 → 手势与滚轮」纯几何布局：鼠标滚轮 3 行 + 触控手势总开关 / 提示 / 两个子组 9 行、分组卡片与「恢复默认」按钮。
// [测试] --settingsaudit / --paneltest
using System;

namespace InkUi;

/// <summary>「手势与滚轮」分类一次布局的完整几何（绘制 / 命中 / 自检共用）。</summary>
internal sealed class GestureWheelGeometry
{
    public readonly UiRect[] Rows = new UiRect[GestureWheelLayout.RowCount];
    public readonly UiRect[] Capsules = new UiRect[GestureWheelLayout.RowCount];
    public readonly UiRect[] GroupHeads = new UiRect[2];
    public readonly UiRect[] ResetLinks = new UiRect[2];
    public readonly UiRect[] SubHeads = new UiRect[2];
    public readonly UiRect[] CardRects = new UiRect[2];
    public UiRect HintRect;
    public float ContentHeight;
}

/// <summary>
/// 「手势与滚轮」段纯几何（与「快捷键」一致的层次）：
///   · 组 1「鼠标滚轮（画笔/批注态）」：卡片内 3 行 + 组头右侧「恢复默认」；
///   · 组 2「触控手势」：卡片内总开关 1 行 + 轻量提示行 + 子组「单指与双指」6 行 + 子组「多指与手掌」3 行；
/// 每行左侧触发名称 + 右侧胶囊；卡片内左右各留 12px 内边距。
/// </summary>
internal static class GestureWheelLayout
{
    public const int WheelGroupStart = 0;
    public const int WheelGroupCount = 3;
    public const int TouchGroupStart = 3;
    public const int TouchMasterRow = 3;
    public const int SingleGroupStart = 4;
    public const int SingleGroupCount = 6;
    public const int MultiGroupStart = 10;
    public const int MultiGroupCount = 3;
    public const int TouchGroupCount = 1 + SingleGroupCount + MultiGroupCount;
    public const int RowCount = WheelGroupCount + TouchGroupCount;

    public const float GroupHeadH = 24f;
    public const float SubHeadH = 22f;
    public const float HintH = 30f;
    public const float RowH = 38f;
    public const float GroupGap = 14f;
    public const float CardPadX = 12f;
    public const float CardPadY = 4f;
    public const float CapsuleH = 26f;
    public const float CapsuleMinW = 112f;
    public const float CapsuleMaxW = 164f;
    public const float CapsuleRightInset = 12f;
    public const float ResetW = 72f;
    public const float ResetH = 22f;

    public static GestureWheelGeometry Compute(float left, float width, float top)
    {
        var g = new GestureWheelGeometry();
        float widthSafe = MathF.Max(120f, width);
        float capW = Math.Clamp(widthSafe * 0.34f, CapsuleMinW, CapsuleMaxW);
        float capX = left + widthSafe - CapsuleRightInset - capW;
        float innerLeft = left + CardPadX;
        float innerW = MathF.Max(1f, widthSafe - CardPadX * 2f);
        float y = top;

        // 组 1：鼠标滚轮（组头 + 圆角卡片内 3 行）
        LayoutGroupHead(g, 0, left, widthSafe, ref y);
        float wheelCardTop = y;
        float wheelCardH = CardPadY * 2f + WheelGroupCount * RowH;
        g.CardRects[0] = UiRect.FromXYWH(left, wheelCardTop, widthSafe, wheelCardH);
        float ry = wheelCardTop + CardPadY;
        LayoutRows(g, WheelGroupStart, WheelGroupCount, left, widthSafe, capX, capW, ref ry);
        y = wheelCardTop + wheelCardH + GroupGap;

        // 组 2：触控手势（组头 + 圆角卡片内总开关 / 提示 / 两个子组）
        LayoutGroupHead(g, 1, left, widthSafe, ref y);
        float touchCardTop = y;
        float touchCardH = CardPadY * 2f + RowH + HintH
                           + SubHeadH + SingleGroupCount * RowH
                           + SubHeadH + MultiGroupCount * RowH;
        g.CardRects[1] = UiRect.FromXYWH(left, touchCardTop, widthSafe, touchCardH);
        ry = touchCardTop + CardPadY;
        LayoutRows(g, TouchMasterRow, 1, left, widthSafe, capX, capW, ref ry);

        g.HintRect = UiRect.FromXYWH(innerLeft, ry, innerW, HintH);
        ry += HintH;

        g.SubHeads[0] = UiRect.FromXYWH(innerLeft, ry, innerW, SubHeadH);
        ry += SubHeadH;
        LayoutRows(g, SingleGroupStart, SingleGroupCount, left, widthSafe, capX, capW, ref ry);

        g.SubHeads[1] = UiRect.FromXYWH(innerLeft, ry, innerW, SubHeadH);
        ry += SubHeadH;
        LayoutRows(g, MultiGroupStart, MultiGroupCount, left, widthSafe, capX, capW, ref ry);

        y = touchCardTop + touchCardH;
        g.ContentHeight = y - top;
        return g;
    }

    private static void LayoutGroupHead(GestureWheelGeometry g, int group,
        float left, float width, ref float y)
    {
        g.GroupHeads[group] = UiRect.FromXYWH(left, y, width, GroupHeadH);
        float resetW = MathF.Min(ResetW, width);
        g.ResetLinks[group] = UiRect.FromXYWH(left + width - resetW,
            y + (GroupHeadH - ResetH) * 0.5f, resetW, ResetH);
        y += GroupHeadH;
    }

    private static void LayoutRows(GestureWheelGeometry g, int start, int count,
        float left, float width, float capX, float capW, ref float y)
    {
        for (int i = 0; i < count; i++)
        {
            int idx = start + i;
            g.Rows[idx] = UiRect.FromXYWH(left, y, width, RowH);
            g.Capsules[idx] = UiRect.FromXYWH(capX, y + (RowH - CapsuleH) * 0.5f, capW, CapsuleH);
            y += RowH;
        }
    }
}
