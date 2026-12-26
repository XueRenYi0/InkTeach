// [职责] 一键顶点字母装饰层（Direct2D 原生）：按 VertexLabels 纯几何生成字母，SolidLabelAtCanvas 轻白底加粗绘制，随变换 / 拖动实时联动。
// [测试] --unittest VertexLabels / --conicpaneltest / --shapetest（只画在共享 DrawStrokeCore，不引入每帧状态）

using System;
using System.Numerics;
using Vortice.Mathematics;

namespace InkEngine;

internal sealed partial class OverlayWindow
{
    private void DrawVertexLabels(Stroke s, Matrix3x2? extra)
    {
        if (s == null || !s.ShowVertexLabels) return;
        // 44×44 卡片小样 / 缩略图保持极致干净：一律不画顶点字母。
        if (s.PreviewNoAux || s.PreviewSmooth || s.PreviewFocusDots) return;
        if (!VertexLabels.SupportsKind(s.Kind)) return;
        Span<VertexLabel> labels = stackalloc VertexLabel[VertexLabels.MaxLabels];
        if (!VertexLabels.TryBuild(s, labels, out int count, out var centerLocal) || count <= 0) return;
        var m = s.Transform * (extra ?? Matrix3x2.Identity);
        float ui = Dpi / 96f;
        var centerCanvas = Vector2.Transform(centerLocal, m);
        var labelCol = VertexLabels.LabelColor(s.Color);
        for (int i = 0; i < count; i++)
        {
            var anchorCanvas = Vector2.Transform(labels[i].Anchor, m);
            var pos = VertexLabels.CanvasPosition(anchorCanvas, centerCanvas, labels[i].LeftDown, ui);
            SolidLabelAtCanvas(pos, VertexLabels.TextOf(labels[i].Id), 0f, 0f, labelCol, ui,
                backing: true, fontLogical: VertexLabels.FontLogical, bold: true);
        }
    }
}
