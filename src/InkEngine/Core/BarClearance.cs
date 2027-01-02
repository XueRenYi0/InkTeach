// [职责] 工具条占着屏幕哪一边、给面板留下哪一块地方：横条、竖条、收起的小球共用这一份判断。
// [测试] --unittest BarClearance

using System;

namespace InkEngine;

/// <summary>工具条占着的那一边；面板用对面那一大块。</summary>
internal enum BarEdge { None = 0, Bottom, Top, Left, Right }

/// <summary>
/// 以前各处都拿"工具条上沿"当可用区的底边，默认它横在屏幕底下。工具条竖到左右两侧时
/// 上沿就在屏幕顶上，图形面板被压得只剩页签，选中操作条被赶到屏幕顶上；
/// 横条拖到屏幕顶上也一样（2027-01-02 学校反馈）。
/// </summary>
internal static class BarClearance
{
    /// <summary>
    /// 工具条把它所在的那块屏分成上、下、左、右四块，最大那块留给面板，它就算占着对面那一边。
    /// 不看"横条还是竖条"：收起的小球没有方向，短条拖到角上时方向也说明不了问题。
    /// </summary>
    public static BarEdge EdgeOf(in RectF monitor, in RectF bar)
    {
        if (bar.IsEmpty || monitor.IsEmpty) return BarEdge.None;
        float w = monitor.MaxX - monitor.MinX, h = monitor.MaxY - monitor.MinY;
        var edge = BarEdge.Bottom;
        float best = (bar.MinY - monitor.MinY) * w;
        void Try(BarEdge e, float area) { if (area > best + 0.5f) { best = area; edge = e; } }
        Try(BarEdge.Top, (monitor.MaxY - bar.MaxY) * w);
        Try(BarEdge.Right, (bar.MinX - monitor.MinX) * h);
        Try(BarEdge.Left, (monitor.MaxX - bar.MaxX) * h);
        return edge;
    }

    /// <summary>
    /// 让开工具条之后剩下的那一块：贴屏幕边留 <paramref name="margin"/>，贴工具条留 <paramref name="gap"/>。
    /// <paramref name="desktop"/> 是所有屏合起来的范围；<paramref name="atX"/> 是面板现在的横向中心，
    /// 竖条把屏幕左右隔开时，靠它分清面板是在这块屏上，还是已经被放到竖条外侧的另一块屏上。
    /// </summary>
    public static RectF Free(in RectF desktop, in RectF monitor, in RectF bar, float atX, float margin, float gap)
    {
        var r = new RectF
        {
            MinX = desktop.MinX + margin, MinY = desktop.MinY + margin,
            MaxX = desktop.MaxX - margin, MaxY = desktop.MaxY - margin,
        };
        switch (EdgeOf(monitor, bar))
        {
            case BarEdge.Bottom: r.MaxY = bar.MinY - gap; break;
            case BarEdge.Top: r.MinY = bar.MaxY + gap; break;
            case BarEdge.Left when atX < monitor.MinX && desktop.MinX < monitor.MinX - 1f: r.MaxX = monitor.MinX - margin; break;
            case BarEdge.Left: r.MinX = bar.MaxX + gap; break;
            case BarEdge.Right when atX > monitor.MaxX && desktop.MaxX > monitor.MaxX + 1f: r.MinX = monitor.MaxX + margin; break;
            case BarEdge.Right: r.MaxX = bar.MinX - gap; break;
        }
        return r;
    }
}
