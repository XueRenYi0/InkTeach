// [职责] P0-3 通用切线 + 三次函数面板/卡片/切换闭环纯逻辑回归（12 类溢出含切线、卡片顺序、开关撤销）。
// [测试] --unittest TangentAndCubic

using System;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal static partial class UnitTestsTangentAndCubic
{
    [UnitTest]
    internal static void TangentAndCubic_Panel_All12OverflowCubicCard_AndToggleUndo()
    {
        // ---- 12 类函数「更多」都含「切线」，且不超过 ContextPanelLayout.MaxMoreRows ----
        var kinds = new (Tool Tool, StrokeKind Kind)[]
        {
            (Tool.Reciprocal, StrokeKind.Reciprocal),
            (Tool.Exponential, StrokeKind.Exponential),
            (Tool.Logarithmic, StrokeKind.Logarithmic),
            (Tool.PowerFunc, StrokeKind.PowerFunc),
            (Tool.Linear, StrokeKind.Linear),
            (Tool.Quadratic, StrokeKind.Quadratic),
            (Tool.CubicFunc, StrokeKind.CubicFunc),
            (Tool.CheckFunc, StrokeKind.CheckFunc),
            (Tool.Sine, StrokeKind.Sine),
            (Tool.Cosine, StrokeKind.Cosine),
            (Tool.Tangent, StrokeKind.Tangent),
            (Tool.Wave, StrokeKind.Wave),
        };
        Check.Equal(12, kinds.Length, file: "TangentAndCubic");
        var layout = new ContextPanelLayout();
        var wide = new RectF { MinX = 0f, MinY = 0f, MaxX = 2000f, MaxY = 1000f };
        var frame = new RectF { MinX = 700f, MinY = 300f, MaxX = 1100f, MaxY = 500f };
        foreach (var (tool, kind) in kinds)
        {
            var s = MakeFunc(tool, kind);
            Check.True(UnifiedShapePanel.TryGetPilot(s, out PilotKind pk) && pk != PilotKind.None,
                $"{kind} 应映射到面板种类", file: "TangentAndCubic");
            var ov = UnifiedShapePanel.OverflowItemsOf(pk);
            Check.True(Array.IndexOf(ov, ContextItemId.FuncTangent) >= 0,
                $"{kind} 的「更多」应含切线", file: "TangentAndCubic");
            Check.True(ov.Length <= ContextPanelLayout.MaxMoreRows,
                $"{kind} 溢出项数 {ov.Length} 不得超过 MaxMoreRows={ContextPanelLayout.MaxMoreRows}", file: "TangentAndCubic");
            Check.True(UnifiedShapePanel.KindOf(ContextItemId.FuncTangent) == ContextItemKind.Toggle,
                "FuncTangent 应为 Toggle", file: "TangentAndCubic");
            Check.Equal("切线", UnifiedShapePanel.ToggleLabel(ContextItemId.FuncTangent), file: "TangentAndCubic");
            Check.True(!UnifiedShapePanel.IsToggleOn(s, ContextItemId.FuncTangent)
                       && UnifiedShapePanel.IsForcedOnByDemo(s, ContextItemId.FuncTangent) == false,
                "切线默认关且不被演示强制", file: "TangentAndCubic");
            s.FuncShowTangent = true;
            Check.True(UnifiedShapePanel.IsToggleOn(s, ContextItemId.FuncTangent), "开关字段映射一致", file: "TangentAndCubic");
            UnifiedShapePanel.ComputeLayout(layout, pk, frame, 1f, wide, 0, false, true, moreOpen: true);
            int moreIdx = -1;
            for (int i = 0; i < layout.MoreCount; i++)
                if (layout.MoreIds[i] == ContextItemId.FuncTangent) { moreIdx = i; break; }
            Check.True(layout.MoreCount == ov.Length && layout.MoreCount <= ContextPanelLayout.MaxMoreRows
                       && moreIdx >= 0,
                $"{kind} 弹层布局不截断切线行（rows={layout.MoreCount}/{ov.Length} idx={moreIdx}）", file: "TangentAndCubic");
        }

        // ---- 三次函数：面板卡片紧跟二次函数、标签/图标/预览、KindOf ----
        var curve = ShapeCatalog.ForCategory("curve");
        int qi = Array.FindIndex(curve, x => x.Tool == Tool.Quadratic);
        int ci = Array.FindIndex(curve, x => x.Tool == Tool.CubicFunc);
        Check.True(qi >= 0 && ci == qi + 1, $"三次函数卡应紧跟二次函数（qi={qi} ci={ci}）", file: "ShapeCatalog");
        Check.Equal("三次函数", curve[ci].Label, file: "ShapeCatalog");
        Check.Equal("三次函数", ToolNames.Of(Tool.CubicFunc), file: "ToolNames");
        var cardPreview = ShapePreview.Create(curve[ci]);
        Check.True(cardPreview.Tool == Tool.CubicFunc && cardPreview.Kind == StrokeKind.CubicFunc
                   && cardPreview.PreviewNoAux && cardPreview.ShowAxes
                   && Near(ElemFuncCubic.EffectiveParamD(cardPreview), -3f, 1e-5f)
                   && ElemFuncCubic.FormatFormula(cardPreview) == "y = x³ - 3x"
                   && cardPreview.MeltToInkParts().Count > 0,
            "三次函数卡片小样应为默认 y=x³−3x 的真实笔迹且可熔墨", file: "ShapePreview");
        var cubic = MakeFunc(Tool.CubicFunc, StrokeKind.CubicFunc);
        Check.True(UnifiedShapePanel.KindOf(cubic) == PilotKind.CubicFunc, "KindOf(CubicFunc) 面板种类", file: "TangentAndCubic");
        Check.Equal("极值/拐点", UnifiedShapePanel.ToggleLabel(cubic, ContextItemId.TrigKeyPoints),
            file: "TangentAndCubic");
        Check.Equal("五点标注", UnifiedShapePanel.ToggleLabel(ContextItemId.TrigKeyPoints), file: "TangentAndCubic");
        var cov = UnifiedShapePanel.OverflowItemsOf(PilotKind.CubicFunc);
        Check.True(cov.Length <= ContextPanelLayout.MaxMoreRows
                   && cov[0] == ContextItemId.TrigKeyPoints
                   && cov[1] == ContextItemId.FuncTangent
                   && Array.IndexOf(cov, ContextItemId.FuncFormula) >= 0
                   && Array.IndexOf(cov, ContextItemId.AxesGrid) >= 0
                   && Array.IndexOf(cov, ContextItemId.FuncInterval) >= 0,
            "三次函数溢出：极值/拐点 / 切线 / 解析式 / 网格 / 区间最值", file: "TangentAndCubic");

        // ---- 切线开关一步撤销 + 与切线手柄联动 ----
        var doc = new InkDocument();
        doc.AddStroke(cubic);
        doc.ClearHistory();
        var act = new SetConicPropAction(cubic, SetConicPropAction.Prop.FuncShowTangent, true);
        Check.True(act.HasChange, "切线开关应有变化", file: "TangentAndCubic");
        act.Redo(doc);
        Check.True(cubic.FuncShowTangent && UnifiedShapePanel.IsToggleOn(cubic, ContextItemId.FuncTangent),
            "Redo 后切线开启", file: "TangentAndCubic");
        var hs = new ShapeHandle[12];
        int hn = SelectionHandles.ShapeHandlesOf(cubic, hs);
        bool hasTangentHandle = false;
        for (int i = 0; i < hn; i++) if (hs[i] == ShapeHandle.FuncTangent) hasTangentHandle = true;
        Check.True(hasTangentHandle, "开切线后出现 FuncTangent 手柄", file: "TangentAndCubic");
        act.Undo(doc);
        Check.True(!cubic.FuncShowTangent, "Undo 后切线关闭", file: "TangentAndCubic");
        hn = SelectionHandles.ShapeHandlesOf(cubic, hs);
        for (int i = 0; i < hn; i++)
            Check.True(hs[i] != ShapeHandle.FuncTangent, "关切线后切点手柄消失", file: "TangentAndCubic");
    }
}
