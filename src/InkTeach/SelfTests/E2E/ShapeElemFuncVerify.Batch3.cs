// [职责] 初等函数第三批（描点作图演示 / 指数对数四线对比 / 三角函数多周期与轴延展 / 曲线页 14 卡小样）离屏出图（--elemfuncshow）。
// [测试] --elemfuncshow
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;
namespace InkTeach;
internal sealed partial class App
{
    // ===================== --elemfuncshow 第三批离屏出图 =====================
    private void ShapeElemFuncBatch3Show(string dir)
    {
        Directory.CreateDirectory(dir);
        bool pageBar0 = BarLayout.PageBarEnabled;
        BarLayout.PageBarEnabled = false;
        float cx = _virtualX + 760f, cy = _virtualY + 520f;
        var ink = new Color4(0.12f, 0.15f, 0.22f, 1f);
        Stroke ExpPlot() => ElemShotStroke(Tool.Exponential, StrokeKind.Exponential, cx, cy, 320f, 520f, ink);
        Stroke LogPlot() => ElemShotStroke(Tool.Logarithmic, StrokeKind.Logarithmic, cx, cy, 520f, 420f, ink);
        Stroke ExpCmp() => ElemShotStroke(Tool.Exponential, StrokeKind.Exponential, cx, cy, 220f, 170f, ink);
        Stroke LogCmp() => ElemShotStroke(Tool.Logarithmic, StrokeKind.Logarithmic, cx, cy, 260f, 220f, ink);
        Stroke Sine2() => ElemShotStroke(Tool.Sine, StrokeKind.Sine, cx, cy, 480f, -100f, ink);

        ElemShot(dir, "elem3-exp-plot-demo", ExpPlot(), s =>
        {
            s.SetFuncParam(2f); s.SetFuncUnitLocal(130f);
            EnterConicDemo(s); s.ConicDemoPlaying = false; s.ConicDemoParam = 0.72f;
            ConicPanel.LayoutRevision++;
        });
        ElemShot(dir, "elem3-log-plot-demo", LogPlot(), s =>
        {
            s.SetFuncParam(2f);
            EnterConicDemo(s); s.ConicDemoPlaying = false; s.ConicDemoParam = 0.72f;
            ConicPanel.LayoutRevision++;
        });
        ElemShot(dir, "elem3-exp-four-compare", ExpCmp(), s =>
        {
            s.ShowAxes = true; s.SetFuncParam(2f); s.SetFuncShowFourCompare(true);
            s.Grid = true; s.InvalidateMetrics();
            ConicPanel.MoreOpen = true; ConicPanel.MoreStroke = s; ConicPanel.LayoutRevision++;
        });
        ElemShot(dir, "elem3-log-four-compare", LogCmp(), s =>
        {
            s.ShowAxes = true; s.SetFuncParam(2f); s.SetFuncShowFourCompare(true);
            s.Grid = true; s.InvalidateMetrics();
            ConicPanel.LayoutRevision++;
        });
        ElemShot(dir, "elem3-sine-2periods-ext", Sine2(), s =>
        {
            s.ShowAxes = true; s.Grid = true;
            s.SetTrigPeriods(2); s.SetFocusTriangle(true); s.SetTrigAxesExtendX(150f);
            s.InvalidateMetrics();
            ConicPanel.DropdownOpen = true; ConicPanel.DropdownStroke = s; ConicPanel.LayoutRevision++;
        });
        ElemShotCurveIcons(dir);
        BarLayout.PageBarEnabled = pageBar0;
    }

    /// <summary>「曲线」分类 14 张卡小样：真实 ShapePreview.Create + 面板卡片圆角框，7 列 × 2 行。</summary>
    private void ElemShotCurveIcons(string dir)
    {
        Doc.Clear(); Doc.ClearHistory();
        Tool = Tool.Marquee; CloseSelectionMenu();
        ConicPanel.DropdownOpen = false; ConicPanel.DropdownStroke = null;
        ConicPanel.MoreOpen = false; ConicPanel.MoreStroke = null;
        Doc.SelectOnly(Array.Empty<Stroke>()); Doc.InvalidateAll();
        ResetLibraryPanelForTest();
        OpenLibraryPanel(LibraryTab.Shapes);
        SetShapeCategory("curve");
        SetLibraryPanelWidthForTest(452f, 208f);   // 7 列 × 2 行 = 14 张
        SettleFrames(400);
        var panel = LibraryPanelRectNow();
        string path = Path.Combine(dir, "elem3-curve-icons-preview.png");
        bool ok = !panel.IsEmpty && OffscreenFloatingShot(path, panel.Inflate(16f));
        Console.WriteLine($"  elem3-curve-icons-preview: {(ok ? "OK" : "失败")}  {path}");
        CloseLibraryPanel();
        ResetLibraryPanelForTest();
    }
}
