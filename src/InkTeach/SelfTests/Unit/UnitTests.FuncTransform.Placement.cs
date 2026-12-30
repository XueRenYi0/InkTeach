// [职责] 图像变换单卡的防挡图智能避让定位 / 拖拽偏移夹取 / 关闭归零纯逻辑回归。
// [测试] --unittest FuncTransform

using System;
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsFuncTransformPlacement
{
    private const float Tol = 0.01f;
    private static bool Near(float a, float b, float tol = Tol) => MathF.Abs(a - b) <= tol;

    internal static float OverlapArea(in RectF a, in RectF b)
    {
        if (a.IsEmpty || b.IsEmpty) return 0f;
        float ow = MathF.Min(a.MaxX, b.MaxX) - MathF.Max(a.MinX, b.MinX);
        float oh = MathF.Min(a.MaxY, b.MaxY) - MathF.Max(a.MinY, b.MinY);
        return ow > 0f && oh > 0f ? ow * oh : 0f;
    }

    [UnitTest]
    internal static void FuncTransform_AvoidPlacement_DragOffset_AndReset()
    {
        var s = UnitTestsFuncTransform.MakeFuncForPlacement();
        var L = new ContextPanelLayout();
        var vp = new RectF { MinX = 0f, MinY = 0f, MaxX = 1920f, MaxY = 1080f };
        var centered = new RectF { MinX = 600f, MinY = 300f, MaxX = 1000f, MaxY = 700f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.SineWave, centered, 1f, vp, 0, false,
            rotateVisible: true, moreOpen: false, keepOut: centered, stroke: s, funcTransformOpen: true);
        var pop = L.FuncTransformPopup;
        Check.True(!pop.IsEmpty && pop.MinX >= centered.MaxX - 0.01f
                   && OverlapArea(pop, centered) <= 0.01f && OverlapArea(pop, L.Card) <= 0.01f,
            $"1920×1080 居中函数：单卡落右侧、与 avoid / card 零重叠 pop=({pop.MinX:F1},{pop.MinY:F1})-({pop.MaxX:F1},{pop.MaxY:F1})",
            file: "FuncTransform");

        var rightFrame = new RectF { MinX = 1300f, MinY = 300f, MaxX = 1700f, MaxY = 700f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.SineWave, rightFrame, 1f, vp, 0, false,
            rotateVisible: true, moreOpen: false, keepOut: rightFrame, stroke: s, funcTransformOpen: true);
        pop = L.FuncTransformPopup;
        Check.True(!pop.IsEmpty && pop.MaxX <= rightFrame.MinX + 0.01f
                   && OverlapArea(pop, rightFrame) <= 0.01f && OverlapArea(pop, L.Card) <= 0.01f,
            $"函数靠右时自动切到 avoid 左侧且零重叠 pop=({pop.MinX:F1},{pop.MinY:F1})-({pop.MaxX:F1},{pop.MaxY:F1})",
            file: "FuncTransform");

        UnifiedShapePanel.ComputeLayout(L, PilotKind.SineWave, centered, 1f, vp, 0, false,
            rotateVisible: true, moreOpen: false, keepOut: centered, stroke: s, funcTransformOpen: true,
            funcExprOpen: false, funcExprTab: 0, funcExprPresetCount: 0,
            funcTransformOffset: new Vector2(5000f, 5000f));
        pop = L.FuncTransformPopup;
        Check.True(!pop.IsEmpty && pop.MinX >= vp.MinX && pop.MaxX <= vp.MaxX
                   && pop.MinY >= vp.MinY && pop.MaxY <= vp.MaxY,
            $"施加正向巨大拖拽偏移后仍被夹紧在 viewport 内 pop=({pop.MinX:F1},{pop.MinY:F1})-({pop.MaxX:F1},{pop.MaxY:F1})",
            file: "FuncTransform");
        UnifiedShapePanel.ComputeLayout(L, PilotKind.SineWave, centered, 1f, vp, 0, false,
            rotateVisible: true, moreOpen: false, keepOut: centered, stroke: s, funcTransformOpen: true,
            funcExprOpen: false, funcExprTab: 0, funcExprPresetCount: 0,
            funcTransformOffset: new Vector2(-5000f, -5000f));
        pop = L.FuncTransformPopup;
        Check.True(!pop.IsEmpty && pop.MinX >= vp.MinX && pop.MaxX <= vp.MaxX
                   && pop.MinY >= vp.MinY && pop.MaxY <= vp.MaxY,
            $"施加负向巨大拖拽偏移后仍被夹紧在 viewport 内 pop=({pop.MinX:F1},{pop.MinY:F1})-({pop.MaxX:F1},{pop.MaxY:F1})",
            file: "FuncTransform");

        UnifiedShapePanel.ComputeLayout(L, PilotKind.SineWave, centered, 1f, RectF.Empty, 0, false,
            rotateVisible: true, moreOpen: false, keepOut: centered, stroke: s, funcTransformOpen: true);
        pop = L.FuncTransformPopup;
        Check.True(Near(pop.MinX, centered.MaxX + UnifiedShapePanel.DropdownGapLogical, 0.01f)
                   && Near(pop.MinY, centered.MinY, 0.01f),
            $"无视口时默认落位 avoid 右侧，仍 100% 不压图形 pop=({pop.MinX:F1},{pop.MinY:F1})",
            file: "FuncTransform");

        // 拖动偏移纳入 LayoutNow 缓存键：偏移变 → 布局立即刷新（不被缓存卡住）
        var doc = new InkDocument();
        var cp = new ConicPanelState();
        var l1 = cp.LayoutNow(doc, s, PilotKind.SineWave, centered, 1f, vp, 0, 0,
            false, false, true, false, 0, 0, true, centered);
        var p1 = l1.FuncTransformPopup;
        cp.FuncTransformOffset = new Vector2(25f, 15f);
        var l2 = cp.LayoutNow(doc, s, PilotKind.SineWave, centered, 1f, vp, 0, 0,
            false, false, true, false, 0, 0, true, centered);
        var p2 = l2.FuncTransformPopup;
        Check.True(Near(p2.MinX, p1.MinX + 25f, 0.5f) && Near(p2.MinY, p1.MinY + 15f, 0.5f),
            $"LayoutNow 缓存键包含 FuncTransformOffset：偏移改变立即重算位置 d=({p2.MinX - p1.MinX:F1},{p2.MinY - p1.MinY:F1})",
            file: "FuncTransform");

        cp.ClearFuncTransformOpen();
        cp.FuncTransformOffset = new Vector2(40f, -30f);
        cp.FuncTransformDragging = true;
        cp.ClearFuncTransformOpen();
        Check.True(cp.FuncTransformOffset == Vector2.Zero && !cp.FuncTransformDragging,
            "关闭图像变换单卡后拖拽偏移与拖动状态自动归零", file: "FuncTransform");
    }
}
