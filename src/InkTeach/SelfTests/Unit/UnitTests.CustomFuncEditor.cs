// [职责] M2 自定义函数公式编辑器回归：自然写法容错（竖线绝对值 / Unicode / 无括号函数 / 参数 a 词法）、一体化浮层状态编辑 / 4 组母图 / 最近历史持久化、布局尺寸与命中同源。
// [测试] --unittest CustomFuncAndTemplates

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

internal static class UnitTestsCustomFuncEditor
{
    private static Stroke MakeCustom(string expr = null, float ox = 100f, float oy = 100f, float half = 90f)
        => UnitTestsCustomFuncAndTemplates.MakeCustom(expr, ox, oy, half);

    private static bool Near(float a, float b, float tol = 1e-3f)
        => UnitTestsCustomFuncAndTemplates.Near(a, b, tol);

    private static float OverlapArea(in RectF a, in RectF b)
    {
        if (a.IsEmpty || b.IsEmpty) return 0f;
        float ow = MathF.Min(a.MaxX, b.MaxX) - MathF.Max(a.MinX, b.MinX);
        float oh = MathF.Min(a.MaxY, b.MaxY) - MathF.Max(a.MinY, b.MinY);
        return ow > 0f && oh > 0f ? ow * oh : 0f;
    }

    [UnitTest]
    internal static void CustomFunc_NaturalNotation_AllTolerantAndParamA()
    {
        // ---- 竖线绝对值（单层 / 并列 / 嵌套 / 全角） ----
        Check.Equal("abs(x^2-2*x)", ElemFuncCustom.PrepareExpression("|x^2-2x|"), file: "CustomFunc");
        Check.Equal("abs(abs(x)-1)", ElemFuncCustom.PrepareExpression("||x|-1|"), file: "CustomFunc");
        Check.Equal("2*abs(x)-abs(x-1)", ElemFuncCustom.PrepareExpression("2|x|-|x-1|"), file: "CustomFunc");
        Check.Equal("abs(x)", ElemFuncCustom.PrepareExpression("｜x｜"), file: "CustomFunc");
        Check.Near(0.75f, ElemFuncCustom.Eval("|x^2-2x|", 0.5f), 1e-4f, file: "CustomFunc");
        Check.Near(1f, ElemFuncCustom.Eval("||x|-1|", -2f), 1e-4f, file: "CustomFunc");
        Check.Near(3f, ElemFuncCustom.Eval("2|x|-|x-1|", 2f), 1e-4f, file: "CustomFunc");
        Check.True(!ElemFuncCustom.Validate("|x", out string barErr)
                   && barErr.Contains("绝对值竖线") && barErr.Contains("未配对"),
            $"未配对竖线应报明确中文错误：{barErr}", file: "CustomFunc");
        Check.True(!ElemFuncCustom.Validate("x|", out string barErr2) && barErr2.Contains("未配对"),
            $"末尾孤立竖线同样报未配对：{barErr2}", file: "CustomFunc");

        // ---- 根号 / Unicode 数学符号 ----
        Check.Equal("sqrt(x+1)", ElemFuncCustom.PrepareExpression("√(x+1)"), file: "CustomFunc");
        Check.Equal("sqrt(x)", ElemFuncCustom.PrepareExpression("√x"), file: "CustomFunc");
        Check.Equal("sqrt(2)", ElemFuncCustom.PrepareExpression("√2"), file: "CustomFunc");
        Check.Equal("pi", ElemFuncCustom.PrepareExpression("π"), file: "CustomFunc");
        Check.Equal("e^x", ElemFuncCustom.PrepareExpression("eˣ"), file: "CustomFunc");
        Check.Equal("e^(-x)", ElemFuncCustom.PrepareExpression("e⁻ˣ"), file: "CustomFunc");
        Check.Equal("x^2+3^3", ElemFuncCustom.PrepareExpression("x²+3³"), file: "CustomFunc");
        Check.Equal("2*x*3/2-1", ElemFuncCustom.PrepareExpression("2·x×3÷2−1"), file: "CustomFunc");
        Check.Equal("(x+1)*2", ElemFuncCustom.PrepareExpression("（x+1）×2"), file: "CustomFunc");
        Check.Near(2f, ElemFuncCustom.Eval("√(x+1)", 3f), 1e-4f, file: "CustomFunc");
        Check.Near(2f, ElemFuncCustom.Eval("√x", 4f), 1e-4f, file: "CustomFunc");
        Check.Near(MathF.Sqrt(2f), ElemFuncCustom.Eval("√2", 0f), 1e-4f, file: "CustomFunc");
        Check.Near(MathF.PI, ElemFuncCustom.Eval("π", 0f), 1e-5f, file: "CustomFunc");

        // ---- 无括号初等函数简写（函数后不是 ( 时自动包紧贴单项式） ----
        Check.Equal("ln(x)", ElemFuncCustom.PrepareExpression("lnx"), file: "CustomFunc");
        Check.Equal("lg(x)", ElemFuncCustom.PrepareExpression("lgx"), file: "CustomFunc");
        Check.Equal("sin(x)", ElemFuncCustom.PrepareExpression("sinx"), file: "CustomFunc");
        Check.Equal("sin(2*x)", ElemFuncCustom.PrepareExpression("sin2x"), file: "CustomFunc");
        Check.Equal("cos(2*x)", ElemFuncCustom.PrepareExpression("cos2x"), file: "CustomFunc");
        Check.Equal("x*ln(x)", ElemFuncCustom.PrepareExpression("xlnx"), file: "CustomFunc");
        Check.Equal("ln(x)/x", ElemFuncCustom.PrepareExpression("lnx/x"), file: "CustomFunc");
        Check.Equal("e^(-x)", ElemFuncCustom.PrepareExpression("e^-x"), file: "CustomFunc");
        Check.Equal("e^(2*x)", ElemFuncCustom.PrepareExpression("e^2x"), file: "CustomFunc");
        Check.Equal("sin(x)-x", ElemFuncCustom.PrepareExpression("sinx-x"), file: "CustomFunc");
        Check.Near(MathF.Log(MathF.E) / MathF.E, ElemFuncCustom.Eval("lnx/x", MathF.E), 1e-4f, file: "CustomFunc");
        Check.Near(MathF.Log10(100f), ElemFuncCustom.Eval("lgx", 100f), 1e-4f, file: "CustomFunc");
        Check.Near(MathF.Sin(0.6f), ElemFuncCustom.Eval("sin2x", 0.3f), 1e-4f, file: "CustomFunc");
        Check.Near(MathF.Cos(0.6f), ElemFuncCustom.Eval("cos2x", 0.3f), 1e-4f, file: "CustomFunc");
        Check.Near(MathF.E, ElemFuncCustom.Eval("xlnx", MathF.E), 1e-4f, file: "CustomFunc");
        Check.Near(1f / MathF.E, ElemFuncCustom.Eval("e^-x", 1f), 1e-4f, file: "CustomFunc");
        Check.Near(MathF.E, ElemFuncCustom.Eval("e^2x", 0.5f), 1e-4f, file: "CustomFunc");
        Check.Near(0f, ElemFuncCustom.Eval("sinx-x", 0f), 1e-5f, file: "CustomFunc");

        // ---- 前缀剥离 y= / f(x)= ----
        Check.Equal("x^2+1", ElemFuncCustom.PrepareExpression("f(x)=x^2+1"), file: "CustomFunc");
        Check.Equal("x^2+1", ElemFuncCustom.PrepareExpression("f(x) = x^2+1"), file: "CustomFunc");
        Check.Equal("x^2+1", ElemFuncCustom.PrepareExpression("y = x^2+1"), file: "CustomFunc");
        Check.Near(5f, ElemFuncCustom.Eval("f(x)=x^2+1", 2f), 1e-4f, file: "CustomFunc");
        Check.Near(5f, ElemFuncCustom.Eval("y = x^2+1", 2f), 1e-4f, file: "CustomFunc");

        // ---- 参数 a 词法检测（M3 铺路） ----
        Check.True(ElemFuncCustom.UsesParamA("a*x"), "a*x 含独立参数 a", file: "CustomFunc");
        Check.True(ElemFuncCustom.UsesParamA("x^2+a"), "x^2+a 含独立参数 a", file: "CustomFunc");
        Check.True(ElemFuncCustom.UsesParamA("2a+1"), "2a 含独立参数 a", file: "CustomFunc");
        Check.True(ElemFuncCustom.UsesParamA("f(x)=a*x-1"), "前缀后参数 a", file: "CustomFunc");
        Check.True(!ElemFuncCustom.UsesParamA("abs(x)+tan(x)+atan(x)"),
            "abs/tan/atan 不得误判为参数 a", file: "CustomFunc");
        Check.True(!ElemFuncCustom.UsesParamA("asin(x)+acos(x)+abs(x)"),
            "asin/acos/abs 不得误判为参数 a", file: "CustomFunc");
        Check.True(!ElemFuncCustom.UsesParamA("x*exp(x)"), "普通表达式不含参数 a", file: "CustomFunc");
        Check.True(!ElemFuncCustom.UsesParamA("x^2-2x"), "x^2-2x 不含参数 a", file: "CustomFunc");
        Check.True(ElemFuncCustom.UsesParamA("a"), "单独 a 算参数", file: "CustomFunc");
        Check.True(!ElemFuncCustom.UsesParamA("abc"), "abc 是完整标识符不是 a", file: "CustomFunc");
    }

    [UnitTest]
    internal static void CustomFunc_EditorState_EditingPresetsAndHistory()
    {
        string oldPath = FuncExprEditorState.HistoryPathOverride;
        bool oldSkip = FuncExprEditorState.SkipRealHistoryPath;
        string tmp = Path.Combine(Path.GetTempPath(), "inkteach-func-h-" + Guid.NewGuid().ToString("N") + ".json");
        FuncExprEditorState.HistoryPathOverride = tmp;
        FuncExprEditorState.SkipRealHistoryPath = true;
        FuncExprEditorState.ReloadHistoryForTests();
        try
        {
            var st = new FuncExprEditorState();
            var stroke = MakeCustom();
            st.Open(stroke);
            AssertEditorOpenAndBasicEditing(st, stroke);
            AssertEditorSelectionWrapAndKeys(st);
            AssertEditorPresetsAndRecent(st, tmp);
            st.Close();
            Check.True(!st.IsOpen && st.Target == null && st.Text == "" && st.Caret == 0
                       && st.SelectAnchor == -1 && st.HoverSlot == -1 && !st.IsValid,
                "Close 清空运行态", file: "CustomFunc");
        }
        finally
        {
            FuncExprEditorState.HistoryPathOverride = oldPath;
            FuncExprEditorState.SkipRealHistoryPath = oldSkip;
            FuncExprEditorState.ReloadHistoryForTests();
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { /* 清理失败不影响主流程 */ }
        }
    }

    private static void AssertEditorOpenAndBasicEditing(FuncExprEditorState st, Stroke stroke)
    {
            Check.True(st.IsOpen && ReferenceEquals(st.Target, stroke)
                       && st.Text == "x*exp(x)" && st.Caret == st.Text.Length
                       && st.SelectAnchor == -1 && st.ActiveTab == 0 && st.HoverSlot == -1,
                "打开编辑器：载入对象表达式、光标置末、无选区", file: "CustomFunc");
            Check.True(st.IsValid && st.PrettyPreview == "y = x·eˣ" && st.ValidationError == "",
                $"合法实时美化预览：{st.PrettyPreview}", file: "CustomFunc");

            // 清空 → 空表达式非法
            st.Clear();
            Check.True(st.Text == "" && st.Caret == 0 && !st.IsValid && st.ValidationError.Length > 0,
                "清空后判非法并给出中文错误", file: "CustomFunc");
            st.Backspace();
            st.Delete();
            st.MoveLeft();
            st.MoveRight();

            // 点 ln()：光标停在括号内；继续输入 x 得 ln(x)
            st.InsertText("ln()", -1);
            Check.True(st.Text == "ln()" && st.Caret == 3 && !st.IsValid,
                "插入 ln() 且光标居中括号内", file: "CustomFunc");
            st.InsertText("x");
            Check.True(st.Text == "ln(x)" && st.Caret == 4 && st.IsValid,
                "括号内补 x 得合法 ln(x)", file: "CustomFunc");

            // 点 | |：光标停在两竖线之间
            st.Clear();
            st.InsertText("||", -1);
            Check.True(st.Text == "||" && st.Caret == 1, "插入 || 光标居中两竖线间", file: "CustomFunc");
            st.InsertText("x-1");
            Check.True(st.Text == "|x-1|" && st.IsValid && st.PrettyPreview == "y = |x - 1|",
                $"竖线内补 x-1 实时美化：{st.PrettyPreview}", file: "CustomFunc");
    }

    private static void AssertEditorSelectionWrapAndKeys(FuncExprEditorState st)
    {
            // 选区包裹：ln() / | | / ( 都包住选中内容
            st.ApplyPreset("x+1");
            st.SelectAll();
            Check.True(st.HasSelection && st.SelStart == 0 && st.SelEnd == 3, "全选选区正确", file: "CustomFunc");
            st.InsertText("ln()");
            Check.True(st.Text == "ln(x+1)" && !st.HasSelection && st.Caret == 7 && st.IsValid,
                $"选区包裹函数括号：{st.Text}", file: "CustomFunc");
            st.ApplyPreset("x-1");
            st.SelectAll();
            st.InsertText("||");
            Check.True(st.Text == "|x-1|" && st.Caret == 5 && !st.HasSelection && st.IsValid,
                $"选区包裹绝对值：{st.Text}", file: "CustomFunc");
            st.ApplyPreset("x");
            st.SelectAll();
            st.InsertText("(");
            Check.True(st.Text == "(x)" && st.Caret == 3 && st.IsValid, $"选区包裹小括号：{st.Text}", file: "CustomFunc");

            // 退格 / 前删 / 光标左右 / Home End / 选区退格
            st.ApplyPreset("ln(x)");
            st.End();
            st.Backspace();
            Check.True(st.Text == "ln(x" && st.Caret == 4 && !st.IsValid, "退格删右括号并转非法", file: "CustomFunc");
            st.Home();
            st.MoveRight();
            st.Delete();
            Check.True(st.Text == "l(x" && st.Caret == 1, "前删删掉 n", file: "CustomFunc");
            st.MoveLeft();
            Check.True(st.Caret == 0, "左移光标到 0", file: "CustomFunc");
            st.MoveRight();
            Check.True(st.Caret == 1, "右移光标到 1", file: "CustomFunc");
            st.End();
            Check.True(st.Caret == st.Text.Length, "End 到末尾", file: "CustomFunc");
            st.SelectAll();
            st.Backspace();
            Check.True(st.Text == "" && st.Caret == 0 && !st.IsValid, "有选区时退格整段删除", file: "CustomFunc");
    }

    private static void AssertEditorPresetsAndRecent(FuncExprEditorState st, string tmp)
    {
            // 4 组模板母图全部合法可画；非法输入禁提交（IsValid=false）
            Check.Equal(4, FuncExprEditorState.TabCount, file: "CustomFunc");
            Check.Equal(6, FuncExprEditorState.PresetCountForTab(FuncExprEditorState.TabDerivative), file: "CustomFunc");
            Check.Equal(6, FuncExprEditorState.PresetCountForTab(FuncExprEditorState.TabTangent), file: "CustomFunc");
            Check.Equal(6, FuncExprEditorState.PresetCountForTab(FuncExprEditorState.TabClassic), file: "CustomFunc");
            Check.Equal(8, FuncExprEditorState.PresetCountForTab(FuncExprEditorState.TabRecent), file: "CustomFunc");
            Check.Equal("exp(x)-a*x-1", st.PresetAt(FuncExprEditorState.TabRecent, 0).Expr, file: "CustomFunc");
            Check.Equal("ln(x)-a*x", st.PresetAt(FuncExprEditorState.TabRecent, 1).Expr, file: "CustomFunc");
            Check.Equal("x^3-3*a*x", st.PresetAt(FuncExprEditorState.TabRecent, 2).Expr, file: "CustomFunc");
            Check.Equal("a*x^2-2*x", st.PresetAt(FuncExprEditorState.TabRecent, 3).Expr, file: "CustomFunc");
            Check.Equal("含参 & 最近", FuncExprEditorState.TabLabel(FuncExprEditorState.TabRecent), file: "CustomFunc");
            Check.Equal("x*exp(x)", st.PresetAt(FuncExprEditorState.TabDerivative, 0).Expr, file: "CustomFunc");
            Check.Equal("x/exp(x)", st.PresetAt(FuncExprEditorState.TabDerivative, 1).Expr, file: "CustomFunc");
            Check.Equal("exp(x)/x", st.PresetAt(FuncExprEditorState.TabDerivative, 2).Expr, file: "CustomFunc");
            Check.Equal("x*ln(x)", st.PresetAt(FuncExprEditorState.TabDerivative, 3).Expr, file: "CustomFunc");
            Check.Equal("ln(x)/x", st.PresetAt(FuncExprEditorState.TabDerivative, 4).Expr, file: "CustomFunc");
            Check.Equal("x/ln(x)", st.PresetAt(FuncExprEditorState.TabDerivative, 5).Expr, file: "CustomFunc");
            Check.Equal("exp(x)-x-1", st.PresetAt(FuncExprEditorState.TabTangent, 0).Expr, file: "CustomFunc");
            Check.Equal("|x^2-2x|", st.PresetAt(FuncExprEditorState.TabClassic, 0).Expr, file: "CustomFunc");
            Check.Equal("ln(sqrt(x^2+1)+x)", st.PresetAt(FuncExprEditorState.TabClassic, 4).Expr, file: "CustomFunc");
            for (int tab = 0; tab < 4; tab++)
            {
                st.SetActiveTab(tab);
                Check.Equal(tab, st.ActiveTab, file: "CustomFunc");
                int count = st.PresetCount;
                Check.True(count >= 4 && count <= FuncExprEditorState.MaxRecent, $"Tab{tab} 母图数 {count}", file: "CustomFunc");
                for (int i = 0; i < count; i++)
                {
                    var item = st.PresetAt(tab, i);
                    Check.True(item.Expr.Length > 0, $"Tab{tab}[{i}] 有表达式", file: "CustomFunc");
                    st.ApplyPreset(item.Expr);
                    Check.True(st.IsValid, $"Tab{tab}[{i}] 母图 {item.Expr} 应可立即画出（{st.ValidationError}）", file: "CustomFunc");
                }
            }
            st.ApplyPreset("sin(x");
            Check.True(!st.IsValid && st.ValidationError.Length > 0, "非法表达式禁止提交", file: "CustomFunc");
            st.ApplyPreset("|x");
            Check.True(!st.IsValid && st.ValidationError.Contains("未配对"), "未配对竖线提示中文错误", file: "CustomFunc");

            // 最近使用：最多 8 条、去重按最近在前、JSON 持久化往返
            for (int i = 0; i < 10; i++) FuncExprEditorState.RecordHistory("x+" + i);
            var snap = FuncExprEditorState.RecentSnapshot();
            Check.Equal(8, snap.Count, file: "CustomFunc");
            Check.Equal("x+9", snap[0], file: "CustomFunc");
            Check.Equal("x+2", snap[7], file: "CustomFunc");
            FuncExprEditorState.RecordHistory("x+5");
            snap = FuncExprEditorState.RecentSnapshot();
            Check.True(snap.Count == 8 && snap[0] == "x+5"
                       && snap.Count(e => e == "x+5") == 1, "重复记录去重提到最前、总数仍 8", file: "CustomFunc");
            FuncExprEditorState.RecordHistory("X+5");
            snap = FuncExprEditorState.RecentSnapshot();
            Check.True(snap.Count == 8 && snap[0] == "X+5" && snap.Count(e => e.Equals("x+5", StringComparison.OrdinalIgnoreCase)) == 1,
                "忽略大小写去重", file: "CustomFunc");
            Check.True(File.Exists(tmp) && File.ReadAllText(tmp).TrimStart().StartsWith("["),
                "最近使用已写为 JSON 数组", file: "CustomFunc");
            FuncExprEditorState.ReloadHistoryForTests();
            snap = FuncExprEditorState.RecentSnapshot();
            Check.True(snap.Count == 8 && snap[0] == "X+5", "重新加载后最近使用完整往返", file: "CustomFunc");
            st.SetActiveTab(FuncExprEditorState.TabRecent);
            Check.Equal(8, st.PresetCount, file: "CustomFunc");
            Check.Equal("X+5", st.PresetAt(FuncExprEditorState.TabRecent, 0).Expr, file: "CustomFunc");
            Check.Equal("x+9", st.PresetAt(FuncExprEditorState.TabRecent, 1).Expr, file: "CustomFunc");
            // 历史里的新公式仍可合法画
            st.ApplyPreset("X+5");
            Check.True(st.IsValid, "最近历史表达式合法", file: "CustomFunc");
    }

    [UnitTest]
    internal static void CustomFunc_EditorAvoidPlacement_DragOffset_AndReset()
    {
        var s = MakeCustom();
        var L = new ContextPanelLayout();
        var vp = new RectF { MinX = 0f, MinY = 0f, MaxX = 1920f, MaxY = 1080f };
        var centered = new RectF { MinX = 600f, MinY = 280f, MaxX = 1000f, MaxY = 760f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.CustomFunc, centered, 1f, vp, 0, false,
            rotateVisible: true, moreOpen: false, keepOut: centered, stroke: s,
            funcTransformOpen: false, funcExprOpen: true,
            funcExprTab: FuncExprEditorState.TabClassic, funcExprPresetCount: 6);
        var pop = L.FuncExprEditorPopup;
        Check.True(!pop.IsEmpty && pop.MinX >= centered.MaxX - 0.01f
                   && OverlapArea(pop, centered) <= 0.01f && OverlapArea(pop, L.Card) <= 0.01f,
            $"1920×1080 居中函数：公式编辑器浮层落右侧、与 avoid / card 零重叠 pop=({pop.MinX:F1},{pop.MinY:F1})-({pop.MaxX:F1},{pop.MaxY:F1})",
            file: "FuncExprEditor");

        var rightFrame = new RectF { MinX = 1300f, MinY = 280f, MaxX = 1700f, MaxY = 760f };
        UnifiedShapePanel.ComputeLayout(L, PilotKind.CustomFunc, rightFrame, 1f, vp, 0, false,
            rotateVisible: true, moreOpen: false, keepOut: rightFrame, stroke: s,
            funcTransformOpen: false, funcExprOpen: true,
            funcExprTab: FuncExprEditorState.TabClassic, funcExprPresetCount: 6);
        pop = L.FuncExprEditorPopup;
        Check.True(!pop.IsEmpty && pop.MaxX <= rightFrame.MinX + 0.01f
                   && OverlapArea(pop, rightFrame) <= 0.01f && OverlapArea(pop, L.Card) <= 0.01f,
            $"函数靠右时公式编辑器自动切到 avoid 左侧且零重叠 pop=({pop.MinX:F1},{pop.MinY:F1})-({pop.MaxX:F1},{pop.MaxY:F1})",
            file: "FuncExprEditor");

        UnifiedShapePanel.ComputeLayout(L, PilotKind.CustomFunc, centered, 1f, vp, 0, false,
            rotateVisible: true, moreOpen: false, keepOut: centered, stroke: s,
            funcTransformOpen: false, funcExprOpen: true,
            funcExprTab: FuncExprEditorState.TabClassic, funcExprPresetCount: 6,
            funcTransformOffset: default, funcExprOffset: new Vector2(5000f, 5000f));
        pop = L.FuncExprEditorPopup;
        Check.True(!pop.IsEmpty && pop.MinX >= vp.MinX && pop.MaxX <= vp.MaxX
                   && pop.MinY >= vp.MinY && pop.MaxY <= vp.MaxY,
            $"施加正向巨大拖拽偏移后公式编辑器仍被夹紧在 viewport 内 pop=({pop.MinX:F1},{pop.MinY:F1})-({pop.MaxX:F1},{pop.MaxY:F1})",
            file: "FuncExprEditor");
        UnifiedShapePanel.ComputeLayout(L, PilotKind.CustomFunc, centered, 1f, vp, 0, false,
            rotateVisible: true, moreOpen: false, keepOut: centered, stroke: s,
            funcTransformOpen: false, funcExprOpen: true,
            funcExprTab: FuncExprEditorState.TabClassic, funcExprPresetCount: 6,
            funcTransformOffset: default, funcExprOffset: new Vector2(-5000f, -5000f));
        pop = L.FuncExprEditorPopup;
        Check.True(!pop.IsEmpty && pop.MinX >= vp.MinX && pop.MaxX <= vp.MaxX
                   && pop.MinY >= vp.MinY && pop.MaxY <= vp.MaxY,
            $"施加负向巨大拖拽偏移后公式编辑器仍被夹紧在 viewport 内 pop=({pop.MinX:F1},{pop.MinY:F1})-({pop.MaxX:F1},{pop.MaxY:F1})",
            file: "FuncExprEditor");

        var doc = new InkDocument();
        var cp = new ConicPanelState();
        var l1 = cp.LayoutNow(doc, s, PilotKind.CustomFunc, centered, 1f, vp, 0, 0,
            false, false, false, true, FuncExprEditorState.TabClassic, 6, true, centered);
        var p1 = l1.FuncExprEditorPopup;
        cp.FuncExprOffset = new Vector2(20f, 12f);
        var l2 = cp.LayoutNow(doc, s, PilotKind.CustomFunc, centered, 1f, vp, 0, 0,
            false, false, false, true, FuncExprEditorState.TabClassic, 6, true, centered);
        var p2 = l2.FuncExprEditorPopup;
        Check.True(Near(p2.MinX, p1.MinX + 20f, 0.5f) && Near(p2.MinY, p1.MinY + 12f, 0.5f),
            $"LayoutNow 缓存键包含 FuncExprOffset：偏移改变立即重算位置 d=({p2.MinX - p1.MinX:F1},{p2.MinY - p1.MinY:F1})",
            file: "FuncExprEditor");

        cp.FuncExprOffset = new Vector2(60f, -40f);
        cp.FuncExprDragging = true;
        cp.ClearFuncExprOffset();
        Check.True(cp.FuncExprOffset == Vector2.Zero && !cp.FuncExprDragging,
            "关闭公式编辑器后拖拽偏移与拖动状态自动归零", file: "FuncExprEditor");
    }

    [UnitTest]
    internal static void CustomFunc_EditorLayout_AndHitSameSource()
    {
        var st = new FuncExprEditorState();
        var s = MakeCustom();
        st.Open(s);
        var L = new ContextPanelLayout();
        var frame = new RectF { MinX = 400f, MinY = 320f, MaxX = 620f, MaxY = 500f };
        var vp0 = new RectF { MinX = 0f, MinY = 0f, MaxX = 1200f, MaxY = 800f };
        AssertEditorLayoutResponsive(s, L, frame);
        AssertEditorLayoutHitSource(s, L, vp0, frame);
        AssertEditorLayoutRecentFull(s, L, vp0, frame);
        AssertEditorKeysMapping();
    }

    private static void AssertEditorLayoutResponsive(Stroke s, ContextPanelLayout L, RectF frame)
    {
        // 1080p / 720p × 0.8 / 1.0 / 1.3 缩放：覆层始终夹进工作区、不越界
        foreach (var vp in new[]
                 {
                     new RectF { MinX = 0f, MinY = 0f, MaxX = 1280f, MaxY = 720f },
                     new RectF { MinX = 0f, MinY = 0f, MaxX = 1920f, MaxY = 1080f },
                 })
        {
            foreach (float dpi in new[] { 0.8f, 1f, 1.3f })
            {
                UnifiedShapePanel.ComputeLayout(L, PilotKind.CustomFunc, frame, dpi, vp, 0, false,
                    rotateVisible: true, moreOpen: false, keepOut: default, stroke: s,
                    funcTransformOpen: false, funcExprOpen: true,
                    funcExprTab: FuncExprEditorState.TabClassic, funcExprPresetCount: 6);
                Check.True(!L.FuncExprEditorPopup.IsEmpty
                           && Near(UnifiedShapePanel.FuncExprWidthLogical * dpi,
                               L.FuncExprEditorPopup.MaxX - L.FuncExprEditorPopup.MinX, 0.5f)
                           && L.FuncExprEditorPopup.MinX >= vp.MinX
                           && L.FuncExprEditorPopup.MaxX <= vp.MaxX
                           && L.FuncExprEditorPopup.MinY >= vp.MinY
                           && L.FuncExprEditorPopup.MaxY <= vp.MaxY,
                    $"公式编辑器浮层宽 384dp 且不越出工作区（vp={vp.MaxX}x{vp.MaxY} dpi={dpi}）", file: "FuncExprEditor");
                // 所有可点击槽位 ≥ 36dp；键盘每键 ≥ 42×36dp
                for (int i = 0; i < UnifiedShapePanel.FuncExprSlotCount; i++)
                {
                    var r = L.FuncExprRects[i];
                    if (r.IsEmpty) continue;
                    float w = r.MaxX - r.MinX, h = r.MaxY - r.MinY;
                    Check.True(h >= 36f * dpi - 0.02f, $"槽位 {(FuncExprSlot)i} 高 ≥36dp（{h / dpi:F1}）", file: "FuncExprEditor");
                    if (UnifiedShapePanel.IsFuncExprKeySlot(i))
                        Check.True(w >= 42f * dpi - 0.02f, $"键盘键 {(FuncExprSlot)i} 宽 ≥42dp（{w / dpi:F1}）", file: "FuncExprEditor");
                    else
                        Check.True(w >= 36f * dpi - 0.02f, $"按钮 {(FuncExprSlot)i} 宽 ≥36dp（{w / dpi:F1}）", file: "FuncExprEditor");
                }
            }
        }
    }

    private static void AssertEditorLayoutHitSource(Stroke s, ContextPanelLayout L, RectF vp0, RectF frame)
    {
        // 默认 1.0 布局：每槽位中心命中自己；非槽位浮层空白返回 Blank；命中与绘制同源
        UnifiedShapePanel.ComputeLayout(L, PilotKind.CustomFunc, frame, 1f, vp0, 0, false,
            rotateVisible: true, moreOpen: false, keepOut: default, stroke: s,
            funcTransformOpen: false, funcExprOpen: true,
            funcExprTab: FuncExprEditorState.TabDerivative, funcExprPresetCount: 6);
        Check.True(!L.FuncExprEditorPopup.IsEmpty && L.MorePopup.IsEmpty && L.FuncTransformPopup.IsEmpty,
            "打开公式编辑器时只展开自己", file: "FuncExprEditor");
        int seenPresets = 0;
        for (int i = 0; i < UnifiedShapePanel.FuncExprSlotCount; i++)
        {
            var r = L.FuncExprRects[i];
            if (r.IsEmpty) continue;
            if (UnifiedShapePanel.IsFuncExprPresetSlot(i)) seenPresets++;
            float cx = (r.MinX + r.MaxX) * 0.5f, cy = (r.MinY + r.MaxY) * 0.5f;
            Check.Equal(i, UnifiedShapePanel.FuncExprSlotAt(L, cx, cy),
                file: "FuncExprEditor");
            var hit = UnifiedShapePanel.HitTest(L, cx, cy);
            Check.True(hit.Kind == ContextHitKind.FuncExprEditorItem && hit.Row == i,
                $"槽位 {(FuncExprSlot)i} 中心命中同一槽位", file: "FuncExprEditor");
        }
        Check.Equal(6, seenPresets, file: "FuncExprEditor");
        float statusY = L.FuncExprRects[(int)FuncExprSlot.Input].MaxY + 10f;
        var blank = UnifiedShapePanel.HitTest(L, (L.FuncExprEditorPopup.MinX + L.FuncExprEditorPopup.MaxX) * 0.5f, statusY);
        Check.True(blank.Kind == ContextHitKind.FuncExprEditorBlank, "状态行空白算浮层空白（吃掉点击不穿透）", file: "FuncExprEditor");
        var outside = UnifiedShapePanel.HitTest(L, L.FuncExprEditorPopup.MaxX + 20f,
            L.FuncExprEditorPopup.MaxY + 20f);
        Check.True(outside.Kind == ContextHitKind.Outside, "浮层外不算编辑器命中", file: "FuncExprEditor");
    }

    private static void AssertEditorLayoutRecentFull(Stroke s, ContextPanelLayout L, RectF vp0, RectF frame)
    {
        // Tab3 历史满 8 条：3 列 × 3 行（8 枚），自适应高度增加，仍然全部 ≥36dp 不越界
        string oldPath = FuncExprEditorState.HistoryPathOverride;
        bool oldSkip = FuncExprEditorState.SkipRealHistoryPath;
        string tmp = Path.Combine(Path.GetTempPath(), "inkteach-func-lay-" + Guid.NewGuid().ToString("N") + ".json");
        FuncExprEditorState.HistoryPathOverride = tmp;
        FuncExprEditorState.SkipRealHistoryPath = true;
        FuncExprEditorState.ReloadHistoryForTests();
        try
        {
            for (int i = 0; i < 8; i++) FuncExprEditorState.RecordHistory("x^2+" + i);
            float h2 = L.FuncExprEditorPopup.MaxY - L.FuncExprEditorPopup.MinY;
            UnifiedShapePanel.ComputeLayout(L, PilotKind.CustomFunc, frame, 1f, vp0, 0, false,
                rotateVisible: true, moreOpen: false, keepOut: default, stroke: s,
                funcTransformOpen: false, funcExprOpen: true,
                funcExprTab: FuncExprEditorState.TabRecent, funcExprPresetCount: 8);
            float h3 = L.FuncExprEditorPopup.MaxY - L.FuncExprEditorPopup.MinY;
            Check.True(!L.FuncExprEditorPopup.IsEmpty && h3 > h2
                       && L.FuncExprEditorPopup.MinX >= vp0.MinX && L.FuncExprEditorPopup.MaxX <= vp0.MaxX
                       && L.FuncExprEditorPopup.MinY >= vp0.MinY && L.FuncExprEditorPopup.MaxY <= vp0.MaxY,
                $"最近使用 8 条时浮层自适应增高且不越界（{h2:F1}→{h3:F1}）", file: "FuncExprEditor");
            int presets = 0;
            for (int i = 0; i < UnifiedShapePanel.FuncExprPresetMax; i++)
            {
                var r = L.FuncExprRects[(int)FuncExprSlot.Preset0 + i];
                if (r.IsEmpty) continue;
                presets++;
                float cx = (r.MinX + r.MaxX) * 0.5f, cy = (r.MinY + r.MaxY) * 0.5f;
                Check.Equal((int)FuncExprSlot.Preset0 + i, UnifiedShapePanel.FuncExprSlotAt(L, cx, cy), file: "FuncExprEditor");
                Check.True(r.MaxY - r.MinY >= 36f - 0.01f && r.MaxX - r.MinX >= 36f - 0.01f,
                    "第 8 枚母图芯片 ≥36dp", file: "FuncExprEditor");
            }
            Check.Equal(8, presets, file: "FuncExprEditor");
        }
        finally
        {
            FuncExprEditorState.HistoryPathOverride = oldPath;
            FuncExprEditorState.SkipRealHistoryPath = oldSkip;
            FuncExprEditorState.ReloadHistoryForTests();
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { /* 清理失败不影响主流程 */ }
        }
    }

    private static void AssertEditorKeysMapping()
    {
        // 键盘键帽与插入映射：32 键（科学 8 / 变量 8 / 数字运算 8+8），下标/偏移正确
        Check.Equal(32, UnifiedShapePanel.FuncExprKeyLabels.Length, file: "FuncExprEditor");
        Check.Equal(32, UnifiedShapePanel.FuncExprKeyInsert.Length, file: "FuncExprEditor");
        Check.Equal(32, UnifiedShapePanel.FuncExprKeyCaretOffset.Length, file: "FuncExprEditor");
        Check.Equal("eˣ", UnifiedShapePanel.FuncExprKeyLabel((int)FuncExprSlot.KeyE), file: "FuncExprEditor");
        Check.Equal("ln()", UnifiedShapePanel.FuncExprKeyInsertText((int)FuncExprSlot.KeyLn), file: "FuncExprEditor");
        Check.Equal(-1, UnifiedShapePanel.FuncExprKeyCaretOffsetOf((int)FuncExprSlot.KeyLn), file: "FuncExprEditor");
        Check.Equal("||", UnifiedShapePanel.FuncExprKeyInsertText((int)FuncExprSlot.KeyAbs), file: "FuncExprEditor");
        Check.Equal(-1, UnifiedShapePanel.FuncExprKeyCaretOffsetOf((int)FuncExprSlot.KeyAbs), file: "FuncExprEditor");
        Check.Equal("| |", UnifiedShapePanel.FuncExprKeyLabel((int)FuncExprSlot.KeyAbs), file: "FuncExprEditor");
        Check.Equal("⌫", UnifiedShapePanel.FuncExprKeyLabel((int)FuncExprSlot.KeyBackspace), file: "FuncExprEditor");
        Check.True(UnifiedShapePanel.IsFuncExprTabSlot((int)FuncExprSlot.Tab3)
                   && UnifiedShapePanel.FuncExprTabIndexOf((int)FuncExprSlot.Tab3) == 3
                   && UnifiedShapePanel.IsFuncExprPresetSlot((int)FuncExprSlot.Preset7)
                   && UnifiedShapePanel.FuncExprPresetIndexOf((int)FuncExprSlot.Preset7) == 7
                   && !UnifiedShapePanel.IsFuncExprKeySlot((int)FuncExprSlot.Apply),
            "槽位分类与下标映射", file: "FuncExprEditor");
    }
}
