// [职责] 画笔不透明度 / 笔槽 5-6 字段兼容 / 属性卡精调区几何的 L1 纯逻辑单测。
// [测试] --unittest PenFine

using InkEngine;
using InkUi;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsPenFine
{
    [UnitTest]
    internal static void PenOpacity_ComposeClamp_AndSwatchChangeKeeps()
    {
        Check.Near(0.1f, global::InkEngine.InkEngine.ClampPenOpacity(0.02f));
        Check.Near(1f, global::InkEngine.InkEngine.ClampPenOpacity(3f));
        Check.Near(1f, global::InkEngine.InkEngine.ClampPenOpacity(float.NaN));

        var baseColor = new Color4(0.8f, 0.2f, 0.1f, 1f);
        var composed = global::InkEngine.InkEngine.ComposePenColor(baseColor, 0.35f);
        Check.Near(0.8f, composed.R);
        Check.Near(0.2f, composed.G);
        Check.Near(0.1f, composed.B);
        Check.Near(0.35f, composed.A);

        var e = new global::InkEngine.InkEngine();
        e.SetPenOpacityFromUi(0.4f);
        Check.Near(0.4f, e.PenOpacity);
        Check.Equal("0.4", e.GetUiPref("penOpacity"));
        // 切色板颜色不能把画笔不透明度重置回 100%。
        e.SetColorFromUi(new Color4(0.1f, 0.2f, 0.9f, 1f));
        Check.Near(0.4f, e.PenOpacity);
        Check.Near(0.4f, e.SnapshotState().PenOpacity);

        e.SetPenWidthFineFromUi(37.2f);
        Check.Near(37f, e.PenWidthLogical);
        e.SetPenWidthFineFromUi(99f);
        Check.Near(40f, e.PenWidthLogical);
        e.SetPenWidthFineFromUi(0.1f);
        Check.Near(1f, e.PenWidthLogical);

        e.SetPenOpacityFromUi(1f);
        Check.True(e.GetUiPref("penOpacity") == null, "默认 1.00 不写项");
        e.SetPenOpacityFromUi(0.05f);
        Check.Near(0.1f, e.PenOpacity);
    }

    [UnitTest]
    internal static void PenShelf_LegacyFive_AndSixFieldRoundTrip()
    {
        var ui = new FullUi();
        // 老格式 5 字段 r,g,b,w,d：Opacity 默认 1，不丢原有颜色/粗细/线型。
        string legacy = "255,0,0,10.00,1;12,34,56,3.00,0;0,0,255,15.00,2;0,128,0,6.00,0";
        Check.True(ui.TryParsePenShelfForTest(legacy), "5 字段老配置应可读取");
        for (int i = 0; i < 4; i++) Check.Near(1f, ui.PenShelfOpacityForTest(i));
        Check.Near(10f, ui.PenShelfWidthForTest(0));
        Check.Equal(StrokeDash.Dashed, ui.PenShelfDashForTest(0));

        string six = ui.FormatPenShelfForTest();
        Check.Equal(4, six.Split(';').Length);
        foreach (string part in six.Split(';'))
            Check.Equal(6, part.Split(',').Length);

        // 新格式 6 字段带 Opacity：写→读往返一致。
        string newer =
            "255,0,0,22.00,1,0.55;12,34,56,3.00,0,1;0,0,255,15.00,2,0.25;0,128,0,6.00,0,1";
        Check.True(ui.TryParsePenShelfForTest(newer), "6 字段新配置应可读取");
        Check.Near(0.55f, ui.PenShelfOpacityForTest(0));
        Check.Near(22f, ui.PenShelfWidthForTest(0));
        Check.Near(0.25f, ui.PenShelfOpacityForTest(2));
        string round = ui.FormatPenShelfForTest();
        Check.True(ui.TryParsePenShelfForTest(round), "新格式写回后应可再读");
        Check.Near(0.55f, ui.PenShelfOpacityForTest(0));
        Check.Near(22f, ui.PenShelfWidthForTest(0));
        Check.Near(0.25f, ui.PenShelfOpacityForTest(2));
        Check.Equal(StrokeDash.Dotted, ui.PenShelfDashForTest(2));

        // 非法字段数直接拒绝；不透明度越界夹回 0.1..1。
        Check.True(!ui.TryParsePenShelfForTest("1,2,3,4"), "4 字段非法应拒绝");
        Check.True(ui.TryParsePenShelfForTest(
            "1,2,3,4,0,0.01;1,2,3,4,0,1;1,2,3,4,0,1;1,2,3,4,0,1"), "越界不透明度应夹取而不是拒绝");
        Check.Near(0.1f, ui.PenShelfOpacityForTest(0));
    }

    [UnitTest]
    internal static void PenFine_GeometryHeight_NoOverflow()
    {
        float baseH = FullUi.PenCardBaseHeightForTest;
        float fineH = FullUi.PenFineHeightForTest;
        Check.Near(294f, baseH, 0.01f);
        // 默认收起 = 老外观高度 100% 不变；展开 = 基础高 + 精调区高。
        Check.Near(baseH, FullUi.PenCardHeightForTest(false), 0.01f);
        Check.Near(baseH + fineH, FullUi.PenCardHeightForTest(true), 0.01f);
        Check.Near(fineH,
            FullUi.PenFinePadTopForTest + FullUi.PenFineRowHeightForTest * 2f
            + FullUi.PenFinePadBottomForTest, 0.01f);
        Check.True(fineH > 80f && FullUi.PenCardHeightForTest(true) <= 720f,
            $"展开高度 {FullUi.PenCardHeightForTest(true):F0} 不应越出常见最小屏高");
    }
}
