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
        bool pageBar0 = BarLayout.PageBarEnabled, zoomBar0 = BarLayout.ZoomBarEnabled;
        BarLayout.PageBarEnabled = BarLayout.ZoomBarEnabled = false;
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
        BarLayout.ZoomBarEnabled = zoomBar0;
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

    /// <summary>M1–M4 核心验收图：变换 2.0 单卡 / 一体化公式编辑器 / 参数滑块副行 / 导数教学三件套。</summary>
    private void ShapeElemFuncM1ToM4Show(string dir)
    {
        Directory.CreateDirectory(dir);
        float cx = _virtualX + 760f, cy = _virtualY + 520f;
        var ink = new Color4(0.12f, 0.15f, 0.22f, 1f);

        FuncMShot(dir, "m1-transform-2.0",
            ElemShotStroke(Tool.Sine, StrokeKind.Sine, cx, cy, 460f, 240f, ink), s =>
        {
            s.ShowAxes = true;
            s.SetFuncTransform(-MathF.PI / 6f, 0f, 2f, 1f,
                (byte)(ElemFuncTransform.MaskAbsOuter | ElemFuncTransform.MaskFlipXAxis
                       | ElemFuncTransform.MaskShiftFirst), true);
            s.SetFuncShowFormula(true);
            s.InvalidateMetrics();
            ConicPanel.DropdownOpen = false; ConicPanel.DropdownStroke = null;
            ConicPanel.MoreOpen = false; ConicPanel.MoreStroke = null;
            ConicPanel.FuncTransformOpen = true; ConicPanel.FuncTransformStroke = s;
            ConicPanel.LayoutRevision++;
        });

        FuncMShot(dir, "m2-expr-editor",
            ElemShotStroke(Tool.CustomFunc, StrokeKind.CustomFunc, cx, cy, 460f, 300f, ink), s =>
        {
            s.ShowAxes = true;
            s.SetCustomFuncExpr("|x^2-2x|");
            s.SetFuncShowFormula(false);
            var ed = ConicPanel.FuncExprEditor;
            ed.Open(s);
            ed.ActiveTab = FuncExprEditorState.TabClassic;
            ed.HoverSlot = -1;
            ConicPanel.DropdownOpen = false; ConicPanel.DropdownStroke = null;
            ConicPanel.MoreOpen = false; ConicPanel.MoreStroke = null;
            ConicPanel.FuncTransformOpen = false; ConicPanel.FuncTransformStroke = null;
            ConicPanel.LayoutRevision++;
        });

        FuncMShot(dir, "m3-param-slider",
            ElemShotStroke(Tool.CustomFunc, StrokeKind.CustomFunc, cx, cy, 460f, 300f, ink), s =>
        {
            s.ShowAxes = true;
            s.SetCustomFuncExpr("exp(x)-a*x-1");
            s.SetCustomFuncParam(1.5f, 5f);
            s.SetFuncShowFormula(true);
            s.InvalidateMetrics();
            ConicPanel.DropdownOpen = false; ConicPanel.DropdownStroke = null;
            ConicPanel.MoreOpen = false; ConicPanel.MoreStroke = null;
            ConicPanel.FuncTransformOpen = false; ConicPanel.FuncTransformStroke = null;
            ConicPanel.LayoutRevision++;
        });

        FuncMShot(dir, "m4-derivative-scanline",
            ElemShotStroke(Tool.CustomFunc, StrokeKind.CustomFunc, cx, cy, 460f, 320f, ink), s =>
        {
            s.ShowAxes = true;
            s.SetCustomFuncExpr("x*exp(x)");
            s.SetFuncShowFormula(true);
            s.SetCustomFuncFlags((byte)(Stroke.CustomFlagDerivative | Stroke.CustomFlagCriticalPoints
                                        | Stroke.CustomFlagScanLine));
            s.SetCustomFuncScanY(-0.2f);
            s.InvalidateMetrics();
            ConicPanel.DropdownOpen = false; ConicPanel.DropdownStroke = null;
            ConicPanel.MoreOpen = false; ConicPanel.MoreStroke = null;
            ConicPanel.FuncTransformOpen = false; ConicPanel.FuncTransformStroke = null;
            ConicPanel.LayoutRevision++;
        });
    }

    /// <summary>单张 M1–M4 截图：区域包含卡片 + ExtraRect + 变换/编辑器浮层 + 函数外框，留 50f 边距。</summary>
    private void FuncMShot(string dir, string name, Stroke s, Action<Stroke> prep)
    {
        Doc.Clear(); Doc.ClearHistory();
        Tool = Tool.Marquee; CloseSelectionMenu();
        ConicPanel.DropdownOpen = false; ConicPanel.DropdownStroke = null;
        ConicPanel.MoreOpen = false; ConicPanel.MoreStroke = null;
        ConicPanel.FuncTransformOpen = false; ConicPanel.FuncTransformStroke = null;
        ConicPanel.FuncTransformOffset = System.Numerics.Vector2.Zero;
        ConicPanel.ClearFuncExprOffset();
        ConicPanel.HoverDropdownRow = -1; ConicPanel.HoverMoreRow = -1; ConicPanel.HoverFuncTransform = -1;
        if (ConicPanel.FuncExprEditor.IsOpen) ConicPanel.FuncExprEditor.Close();
        ConicPanel.FuncExprEditorFocusBorrowed = false;
        Doc.AddStroke(s); Doc.ClearHistory();
        Doc.SelectOnly(new[] { s });
        SettleFrames(120);
        prep?.Invoke(s);
        Doc.InvalidateAll();
        SettleFrames(100);
        var L = UnifiedPanelLayoutNow();
        var region = UnifiedPanelKeepOut(s, LiveSelectionFrame.CanvasAabb);
        var frame = SelectionHandles.FrameOf(new[] { s }).CanvasAabb;
        if (!frame.IsEmpty) region.Add(frame);
        if (L != null)
        {
            region.Add(L.Card);
            if (!L.ExtraRect.IsEmpty) region.Add(L.ExtraRect);
            if (!L.DropdownPopup.IsEmpty) region.Add(L.DropdownPopup);
            if (!L.MorePopup.IsEmpty) region.Add(L.MorePopup);
            if (!L.FuncTransformPopup.IsEmpty) region.Add(L.FuncTransformPopup);
            if (!L.FuncExprEditorPopup.IsEmpty) region.Add(L.FuncExprEditorPopup);
            var sm = SelectionMenuRectNow();
            if (!sm.IsEmpty) region.Add(sm);
        }
        if (region.IsEmpty) return;
        string path = Path.Combine(dir, name + ".png");
        bool ok = OffscreenFloatingShot(path, region.Inflate(50f));
        Console.WriteLine($"  {name}: {(ok ? "OK" : "失败")}  {path}");
    }
}
