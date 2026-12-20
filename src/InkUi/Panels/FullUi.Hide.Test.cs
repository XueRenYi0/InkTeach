// [职责] 贴边隐藏四边自检（--hidetest）：底/顶/左/右四边露头把手与未锁定属性卡防误收。
// [测试] --hidetest

using System;
using System.Numerics;

namespace InkUi;

public sealed partial class FullUi
{
    /// <summary>
    /// `--hidetest`：只验“贴边隐藏露出来的那一条”的几何与显示条件，不依赖合成鼠标。
    ///
    /// 正常态必须只有 C 方案的底边细线，不能有顶部色带；贴底且 peek≈0 时才允许
    /// 画露头色带。展开态宽度 = 主条整条宽，球收起态 = 56px 把手。
    /// </summary>
    internal int HideSelfTest()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-34} {detail}");
        }

        // ---- 正常态：贴边隐藏关着，工具条完整，顶部不许出色带 ----
        SetHideEnabledForTest(false);
        SetExpandForTest(1f);
        ForcePeekForTest(1f);
        SetAnchorForTest(null);
        PrepareFrame();
        var normal = QueryBounds();
        Check("正常态：不画露头色带", !PeekTabShownForTest);
        Check("正常态：工具条完整可见", normal.MaxY - normal.MinY > 40f,
              $"占用高 {normal.MaxY - normal.MinY:F1}");

        // ---- 展开态贴底 + peek 0：只剩露头，色带整条宽 ----
        SetHideEnabledForTest(true);
        float left = (_screen.MinX + _screen.MaxX - ExpandedWidthForTest) * 0.5f;
        SetAnchorForTest(new Vector2(left, _screen.MaxY - Tokens.BarHeight));
        SetExpandForTest(1f);
        ForcePeekForTest(0f);
        PrepareFrame();
        var peek = QueryBounds();
        var box = PeekTabBoxForTest;
        Check("贴底收着：只剩露头", peek.MaxY - peek.MinY <= 12f,
              $"占用 {peek.MaxX - peek.MinX:F1}×{peek.MaxY - peek.MinY:F1}");
        Check("贴底收着：露头色带出现", PeekTabShownForTest);
        Check("展开态色带 = 主条整条宽",
              MathF.Abs((box.MaxX - box.MinX) - (peek.MaxX - peek.MinX)) < 1.5f,
              $"色带 {box.MaxX - box.MinX:F1}，占用 {peek.MaxX - peek.MinX:F1}");
        Check("色带厚度 = 露头厚度",
              MathF.Abs((box.MaxY - box.MinY) - (peek.MaxY - peek.MinY)) < 1.5f,
              $"色带 {box.MaxY - box.MinY:F1}，占用 {peek.MaxY - peek.MinY:F1}");
        Check("色带颜色 = 当前笔色", SameColor(PeekTabColorForTest, _host.State.PaletteBase));

        // ---- 关掉贴边隐藏：立刻回到正常态，色带消失 ----
        SetHideEnabledForTest(false);
        ForcePeekForTest(1f);
        PrepareFrame();
        var restored = QueryBounds();
        Check("恢复：色带消失", !PeekTabShownForTest);
        Check("恢复：工具条完整可见", restored.MaxY - restored.MinY > 40f,
              $"占用高 {restored.MaxY - restored.MinY:F1}");

        // ---- 球收起态：仍是 56px 把手，宽度不变 ----
        SetHideEnabledForTest(true);
        SetAnchorForTest(new Vector2(left, _screen.MaxY - Tokens.Ball));
        SetExpandForTest(0f);
        ForcePeekForTest(0f);
        PrepareFrame();
        var ballPeek = QueryBounds();
        var ballBox = PeekTabBoxForTest;
        Check("球收起：露头色带出现", PeekTabShownForTest);
        Check("球收起：把手宽度 = 球直径 56px",
              MathF.Abs((ballBox.MaxX - ballBox.MinX) - Tokens.PeekTab) < 1.5f,
              $"色带 {ballBox.MaxX - ballBox.MinX:F1}，期望 {Tokens.PeekTab:F0}");
        Check("球收起：把手厚度 = 露头厚度",
              MathF.Abs((ballBox.MaxY - ballBox.MinY) - (ballPeek.MaxY - ballPeek.MinY)) < 1.5f,
              $"色带 {ballBox.MaxY - ballBox.MinY:F1}，占用 {ballPeek.MaxY - ballPeek.MinY:F1}");

        HideFourEdgesChecks(Check);

        // 收尾：回正常态，别把贴边隐藏/锚点留给后续用例
        CardResetForTest();
        SetHideEnabledForTest(false);
        SetExpandForTest(1f);
        ForcePeekForTest(1f);
        SetAnchorForTest(null);
        PrepareFrame();

        Console.WriteLine($"  hidetest: {pass} 通过 / {fail} 失败");
        return fail == 0 ? 0 : 1;
    }

    /// <summary>贴边隐藏下半段：顶 / 左 / 右三边露头把手，以及未锁定属性卡打开期间不收。</summary>
    private void HideFourEdgesChecks(Action<string, bool, string> check)
    {
        float left = (_screen.MinX + _screen.MaxX - ExpandedWidthForTest) * 0.5f;
        SetHideEnabledForTest(true);
        SetExpandForTest(1f);
        ForcePeekForTest(0f);

        // ---- 四边贴边隐藏：顶 / 左 / 右 ----
        SetAnchorForTest(new Vector2(left, _screen.MinY));
        PrepareFrame();
        var topPeek = QueryBounds();
        check("贴顶收着：露头色带出现且只剩顶边",
              PeekTabShownForTest && topPeek.MinY <= _screen.MinY + 1f
              && topPeek.MaxY - topPeek.MinY <= 12f,
              $"占用 {topPeek.MaxX - topPeek.MinX:F1}×{topPeek.MaxY - topPeek.MinY:F1} MinY {topPeek.MinY:F1}");

        ForcePeekForTest(0f);
        SetAnchorForTest(new Vector2(_screen.MinX, 200f));
        PrepareFrame();
        var leftPeek = QueryBounds();
        check("贴左收着：露头色带出现且只剩左边垂直把手",
              PeekTabShownForTest && leftPeek.MinX <= _screen.MinX + 1f
              && leftPeek.MaxX - leftPeek.MinX <= 12f,
              $"占用 {leftPeek.MaxX - leftPeek.MinX:F1}×{leftPeek.MaxY - leftPeek.MinY:F1} MinX {leftPeek.MinX:F1}");

        ForcePeekForTest(0f);
        SetAnchorForTest(new Vector2(_screen.MaxX - ExpandedWidthForTest, 200f));
        PrepareFrame();
        var rightPeek = QueryBounds();
        check("贴右收着：露头色带出现且只剩右边垂直把手",
              PeekTabShownForTest && rightPeek.MaxX >= _screen.MaxX - 1f
              && rightPeek.MaxX - rightPeek.MinX <= 12f,
              $"占用 {rightPeek.MaxX - rightPeek.MinX:F1}×{rightPeek.MaxY - rightPeek.MinY:F1} MaxX {rightPeek.MaxX:F1}");

        // ---- 未锁定属性卡打开期间不收；关卡片后恢复可收 ----
        CardResetForTest();
        SetHideEnabledForTest(true);
        SetAnchorForTest(new Vector2(left, _screen.MaxY - Tokens.BarHeight));
        SetExpandForTest(1f);
        ForcePeekForTest(1f);
        OpenBandCardForCellForTest(3);
        PrepareFrame();
        bool cardKeepsOpen = PeekForTest > 0.99f && PeekTargetForTest > 0.99f && !CardsHiddenForTest;
        CloseBandCard(3);
        ExpirePeekHoldForTest();
        PrepareFrame();
        bool canCollapse = PeekTargetForTest <= 0.01f;
        check("未锁定属性卡打开期间不收，关卡片后恢复可收",
              cardKeepsOpen && canCollapse,
              $"卡开={cardKeepsOpen} 关后可收={canCollapse}");

        // ---- 回归：贴边隐藏开启 + 非贴边位置，退出尾按钮必须始终可见 ----
        bool boardWas = _host != null && _host.State.Board;
        if (_host != null && !_host.State.Board) _host.Commands.SetBoard(true);
        PrepareFrame();

        SetHideEnabledForTest(true);
        SetAnchorForTest(null);
        SetExpandForTest(1f);
        ForcePeekForTest(1f);
        ExpirePeekHoldForTest();
        PrepareFrame();
        bool nonDockTail = PeekForTest >= 0.99f && PeekTargetForTest >= 0.99f && TailShownForTest;
        check("非贴边：退出按钮常显不收起",
              nonDockTail,
              $"peek={PeekForTest:F2} target={PeekTargetForTest:F2} 尾按钮={TailShownForTest}");

        // ---- 回归：贴底收起时退出尾按钮隐藏，露头展开后恢复可见 ----
        SetAnchorForTest(new Vector2(left, _screen.MaxY - Tokens.BarHeight));
        ForcePeekForTest(0f);
        PrepareFrame();
        bool dockedTailHidden = !TailShownForTest;
        ForcePeekForTest(1f);
        PrepareFrame();
        bool dockedTailShown = TailShownForTest;
        check("贴底收起尾按钮隐藏，露头恢复可见",
              dockedTailHidden && dockedTailShown,
              $"收起隐藏={dockedTailHidden} 展开可见={dockedTailShown}");

        // 收尾还原白板态、贴边隐藏开关与锚点
        if (_host != null && _host.State.Board != boardWas)
            _host.Commands.SetBoard(boardWas);
        SetHideEnabledForTest(false);
        SetExpandForTest(1f);
        ForcePeekForTest(1f);
        SetAnchorForTest(null);
        PrepareFrame();
    }
}
