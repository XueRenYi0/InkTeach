// [职责] 属性卡片的零输入自检（--cardtest / --cardstacktest）。
// [测试] --cardtest / --cardstacktest

using System;
using System.Numerics;
using InkEngine;
using Vortice.DCommon;
using Vortice.Mathematics;

namespace InkUi;

public sealed partial class FullUi
{
    private sealed class CardStackChecks
    {
        public int Pass;
        public int Fail;
        public void Check(string name, bool ok, string detail = "")
        {
            if (ok) Pass++; else Fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-38} {detail}");
        }
    }

    /// <summary>
    /// `--cardtest`：属性卡片的**零输入**自检。
    ///
    /// 为什么单独一条：`--paneltest` 要合成鼠标（本机/CI 常 SKIP），而卡片这套
    /// 状态机（开关 / 锁定 / 点外面关 / 命中分区 / 夹进屏幕）**根本不需要真输入**——
    /// 直接调方法就能验。这样这条自检在任何机器上都跑得动。
    /// </summary>
    internal int CardSelfTest()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-30} {detail}");
        }

        CardResetForTest();
        _host.Commands.SetTool(Tool.Pen);
        SelectBandCellForTest(3);

        // ---- 开关 ----
        Check("初始：卡片关着", !CardOpenNow);
        ToggleBandCard();
        Check("toggle 一次：打开", CardOpenNow);
        ToggleBandCard();
        Check("toggle 两次：关闭", !CardOpenNow);

        // ---- 几何 / 命中 / 布局（拆到 CardLayoutSelfTest，避免本方法超过 120 行）----
        OpenBandCard();
        SetExpandForTest(1f);
        var (geometryPass, geometryFail) = CardLayoutSelfTest();
        pass += geometryPass; fail += geometryFail;

        // ---- 点外面 = 关（未锁定）----
        Check("点画布前：开着", CardOpenNow);
        CardPointerDown(_screen.MinX + 20f, _screen.MinY + 20f, false);
        Check("未锁定点画布：关闭", !CardOpenNow);

        // ---- 锁定：点画布不关 ----
        OpenBandCard();
        EnsureCard(ActiveBandCell).Pinned = true;
        CardPointerDown(_screen.MinX + 400f, _screen.MinY + 400f, false);
        Check("锁定后点画布：仍开着", CardOpenNow);

        // ---- 点面板自己身上不算"外面"（否则点笔格关不掉）----
        var bar = BarRect();
        CardPointerDown((bar.MinX + bar.MaxX) * 0.5f, (bar.MinY + bar.MaxY) * 0.5f, false);
        Check("点主条不算外面：仍开着", CardOpenNow || CardState(ActiveBandCell)?.Pinned == true);

        // 卡片空白（色片行距）也算卡片：不能关、更不能穿透到下面
        EnsureCard(ActiveBandCell).Pinned = false;
        var padA = CardSwatchRect(0);
        Check("点卡片行距：不关卡片（也不穿透）",
              CardPointerDown((padA.MinX + padA.MaxX) * 0.5f,
                              padA.MaxY + Tokens.CardSwatchGap * 0.5f, false) && CardOpenNow);
        CardPointerUp();   // 空白按下现在会起拖，收个尾，别把 dragging 留给下一段

        // ---- 4 支笔槽：点第 3 支，颜色/粗细/线型一起换 ----
        {
            EnsurePenShelf(_host.State);
            var ps = PenSlotRect(2);
            CardPointerDown((ps.MinX + ps.MaxX) * 0.5f, (ps.MinY + ps.MaxY) * 0.5f, false);
            Check("点第 3 支笔：激活 + 颜色/粗细/线型套上",
                  _penShelfActive == 2
                  && SameColor(_host.State.PaletteBase, _penShelf[2].Color)
                  && MathF.Abs(_host.State.Width - _penShelf[2].Width) < 0.01f
                  && _host.State.Dash == _penShelf[2].Dash,
                  $"槽 {_penShelfActive}，宽 {_host.State.Width:F1}，线型 {_host.State.Dash}");
            // 落盘 → 读回（模拟重启）
            SavePenShelfForTest();
            _penShelfLoaded = false;
            EnsurePenShelf(_host.State);
            Check("笔槽落盘并读回", _penShelfActive == 2
                  && MathF.Abs(_penShelf[2].Width - 10f) < 0.01f,
                  $"槽 {_penShelfActive}，宽 {_penShelf[2].Width:F1}");
        }

        // ---- 图钉：切换锁定，不动画笔属性 ----
        {
            var beforeWidth = _host.State.Width;
            var pinBtn = CardBtnRect(1);
            CardPointerDown((pinBtn.MinX + pinBtn.MaxX) * 0.5f,
                            (pinBtn.MinY + pinBtn.MaxY) * 0.5f, false);
            Check("点图钉：切换锁定", CardState(ActiveBandCell)?.Pinned == true);
            Check("切图钉不动粗细", MathF.Abs(_host.State.Width - beforeWidth) < 0.01f);
            CardPointerDown((pinBtn.MinX + pinBtn.MaxX) * 0.5f,
                            (pinBtn.MinY + pinBtn.MaxY) * 0.5f, false);   // 解锁
        }

        // ---- 关闭：只关卡片，不改属性；位置保留（本次会话） ----
        {
            var beforeWidth = _host.State.Width;
            var st = EnsureCard(ActiveBandCell);
            st.HasCustomPos = true;
            st.Pos = new Vector2(100f, 100f);
            BandCardSession.SetPos(ActiveBandCell, st.Pos);
            var closeBtn = CardBtnRect(0);
            CardPointerDown((closeBtn.MinX + closeBtn.MaxX) * 0.5f,
                            (closeBtn.MinY + closeBtn.MaxY) * 0.5f, false);
            Check("点关闭：卡片关、属性不动、位置保留",
                  !CardOpenNow && MathF.Abs(_host.State.Width - beforeWidth) < 0.01f
                  && st.HasCustomPos && MathF.Abs(st.Pos.X - 100f) < 0.01f
                  && MathF.Abs(st.Pos.Y - 100f) < 0.01f);
            BandCardSession.Clear();
        }

        // ---- 5 档粗细：点最粗档，宽度到引擎全档表最后一档 ----
        {
            OpenBandCard();
            var w4 = CardWidthPresetRect(4);
            CardPointerDown((w4.MinX + w4.MaxX) * 0.5f, (w4.MinY + w4.MaxY) * 0.5f, false);
            Check("点第 5 档：宽度到最粗",
                  MathF.Abs(_host.State.Width - CardWidthPresetValue(4)) < 0.01f,
                  $"宽度 = {_host.State.Width:F1}");
        }

        // ---- 其余工具卡片（激光 / 文本 / 橡皮 / 选择 / 截屏 / 荧光笔）----
        var (toolPass, toolFail) = CardToolSelfTests();
        pass += toolPass; fail += toolFail;

        CardResetForTest();
        Console.WriteLine();
        Console.WriteLine($"cardtest: {pass} 通过 / {fail} 失败");
        return fail == 0 ? 0 : 1;
    }

    /// <summary>其余工具卡片的入口（从 CardSelfTest 拆出，避免单个方法超过 120 行）。</summary>
    private (int Pass, int Fail) CardToolSelfTests()
    {
        int pass = 0, fail = 0;

        var (laserPass, laserFail) = CardLaserSelfTest();
        pass += laserPass; fail += laserFail;

        var (textPass, textFail) = CardTextSelfTest();
        pass += textPass; fail += textFail;

        var (eraserPass, eraserFail) = CardEraserSelfTest();
        pass += eraserPass; fail += eraserFail;

        var (selPass, selFail) = CardSelectSelfTest();
        pass += selPass; fail += selFail;

        var (capPass, capFail) = CardCaptureSelfTest();
        pass += capPass; fail += capFail;

        var (hlPass, hlFail) = CardHighlighterSelfTest();
        pass += hlPass; fail += hlFail;

        var (pfPass, pfFail) = CardPenFineSelfTest();
        pass += pfPass; fail += pfFail;
        return (pass, fail);
    }

    /// <summary>画笔属性卡精调区：▾/▴ 展开收起、两行滑条、滚轮微调、笔槽不透明度联动。</summary>
    private (int Pass, int Fail) CardPenFineSelfTest()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-30} {detail}");
        }

        CardResetForTest();
        _host.Commands.SetTool(Tool.Pen);
        SelectBandCellForTest(3);
        OpenBandCard();
        SetExpandForTest(1f);

        var r0 = CardRect();
        Check("画笔卡默认收起：高度=294 老外观不变",
              MathF.Abs((r0.MaxY - r0.MinY) - CardHForPen) < 0.5f,
              $"高 {r0.MaxY - r0.MinY:F0}");
        var toggle = CardPenFineToggleRect();
        float tx = (toggle.MinX + toggle.MaxX) * 0.5f, ty = (toggle.MinY + toggle.MaxY) * 0.5f;
        Check("粗细行最右 ▾ 按钮可命中、不压 5 个圆点",
              CardHit(tx, ty) == CardZonePenFineToggle
              && CardWidthPresetRect(4).MaxX < toggle.MinX,
              $"按钮 x={toggle.MinX:F0}..{toggle.MaxX:F0}");

        CardPointerDown(tx, ty, false);
        var rExp = CardRect();
        var area = CardPenFineAreaRect();
        var dash0 = CardDashRect(0);
        bool controlsInside = !area.IsEmpty && area.MaxY <= dash0.MinY + 0.01f
            && CardPenFineRowRect(0).MinY >= area.MinY - 0.01f
            && CardPenFineRowRect(1).MaxY <= area.MaxY + 0.01f
            && area.MinY >= CardWidthRowRect().MaxY - 0.01f;
        Check("点 ▾ 展开：高+88、落盘 penFineOpen=1、在卡片内",
              PenFineOpenForTest && _host.GetPref("penFineOpen") == "1"
              && MathF.Abs((rExp.MaxY - rExp.MinY) - (CardHForPen + FullUi.PenFineHeightForTest)) < 0.5f
              && rExp.MinY >= _screen.MinY - 0.5f && rExp.MaxY <= _screen.MaxY + 0.5f
              && controlsInside,
              $"高 {rExp.MaxY - rExp.MinY:F0}，y={rExp.MinY:F0}..{rExp.MaxY:F0}");
        var wtrack = CardPenFineTrackRect(0);
        var otrack = CardPenFineTrackRect(1);
        var wcap = CardPenFineCapsuleRect(0);
        Check("精调区两条滑条/读数胶囊可命中",
              CardHit((wtrack.MinX + wtrack.MaxX) * 0.5f, (wtrack.MinY + wtrack.MaxY) * 0.5f) == CardZonePenFineWidthTrack
              && CardHit((otrack.MinX + otrack.MaxX) * 0.5f, (otrack.MinY + otrack.MaxY) * 0.5f) == CardZonePenFineOpacityTrack
              && CardHit((wcap.MinX + wcap.MaxX) * 0.5f, (wcap.MinY + wcap.MaxY) * 0.5f) == CardZonePenFineWidthCapsule);

        float wy = (wtrack.MinY + wtrack.MaxY) * 0.5f, oy = (otrack.MinY + otrack.MaxY) * 0.5f;
        float rightX = wtrack.MaxX - Tokens.SliderKnob * 0.5f;
        float leftX = wtrack.MinX + Tokens.SliderKnob * 0.5f;
        CardPointerDown((leftX + rightX) * 0.5f, wy, false);
        CardPointerMove(rightX, wy);
        bool width40 = MathF.Abs(_host.State.PenWidth - 40f) < 0.01f;
        CardPointerMove(leftX, wy);
        bool width1 = MathF.Abs(_host.State.PenWidth - 1f) < 0.01f;
        Check("拖粗细滑条：实时 1~40px 连续可调", width40 && width1 && PenFineDraggingForTest,
              $"40={_host.State.PenWidth:F1} 后 1={_host.State.PenWidth:F1}");
        CardPointerUp();

        float oright = otrack.MaxX - Tokens.SliderKnob * 0.5f;
        float oleft = otrack.MinX + Tokens.SliderKnob * 0.5f;
        CardPointerDown(oright, oy, false);
        CardPointerMove(oleft, oy);
        Check("拖不透明度滑条：10%~100% 连续可调",
              MathF.Abs(_host.State.PenOpacity - 0.1f) < 0.011f,
              $"opacity={_host.State.PenOpacity:F2}");
        CardPointerUp();

        float wBefore = _host.State.PenWidth;
        bool wheelW = Wheel(wcap.MaxX - 4f, wy, 120);
        float opBefore = _host.State.PenOpacity;
        bool wheelO = Wheel(oleft, oy, 120);
        Check("滑条/读数胶囊上滚轮：粗细±1px、不透明度±5%",
              wheelW && MathF.Abs(_host.State.PenWidth - MathF.Min(40f, wBefore + 1f)) < 0.01f
              && wheelO && MathF.Abs(_host.State.PenOpacity - MathF.Min(1f, opBefore + 0.05f)) < 0.011f,
              $"宽 {wBefore:F0}→{_host.State.PenWidth:F0}，透明度 {opBefore:F2}→{_host.State.PenOpacity:F2}");

        _host.Commands.SetPenOpacity(0.4f);
        SyncPenShelf(_host.State, force: true);
        int active = _penShelfActive;
        bool synced = MathF.Abs(_penShelf[active].Opacity - 0.4f) < 0.01f;
        int other = (active + 1) % PenShelfCount;
        float otherOp = _penShelf[other].Opacity;
        ApplyPenPreset(other);
        bool otherApplied = MathF.Abs(_host.State.PenOpacity - otherOp) < 0.011f;
        ApplyPenPreset(active);
        bool backApplied = MathF.Abs(_host.State.PenOpacity - 0.4f) < 0.011f;
        Check("笔槽联动：滑条写回当前槽、切槽套用不透明度",
              synced && otherApplied && backApplied,
              $"当前槽 {active}，opacity={_host.State.PenOpacity:F2}");

        var w2 = CardWidthPresetRect(2);
        CardPointerDown((w2.MinX + w2.MaxX) * 0.5f, (w2.MinY + w2.MaxY) * 0.5f, false);
        Check("点 5 档圆点：粗细更新并同步滑条读数",
              MathF.Abs(_host.State.PenWidth - CardWidthPresetValue(2)) < 0.01f,
              $"宽 {_host.State.PenWidth:F1}");

        var toggleBack = CardPenFineToggleRect();
        CardPointerDown((toggleBack.MinX + toggleBack.MaxX) * 0.5f,
                        (toggleBack.MinY + toggleBack.MaxY) * 0.5f, false);
        var rBack = CardRect();
        Check("点 ▴ 收起：恢复 294 高、偏好清空",
              !PenFineOpenForTest && _host.GetPref("penFineOpen") == null
              && MathF.Abs((rBack.MaxY - rBack.MinY) - CardHForPen) < 0.5f,
              $"高 {rBack.MaxY - rBack.MinY:F0}");
        _host.Commands.SetPenOpacity(1f);
        CloseBandCard();
        _host.Commands.SetTool(Tool.Pen);
        SelectBandCellForTest(3);
        CardResetForTest();
        return (pass, fail);
    }

    /// <summary>几何 / 命中 / 布局三段（从 CardSelfTest 拆出，避免单个方法超过 120 行）。</summary>
    private (int Pass, int Fail) CardLayoutSelfTest()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-30} {detail}");
        }

        var r = CardRect();
        Check("宽度 = Tokens.CardW",
              MathF.Abs((r.MaxX - r.MinX) - Tokens.CardW) < 0.5f,
              $"{r.MaxX - r.MinX:F1}");
        Check("高度 = 标题+两行色片+两行内容",
              MathF.Abs((r.MaxY - r.MinY) - CardHForPen) < 0.5f,
              $"{r.MaxY - r.MinY:F1}（应 {CardHForPen:F1}）");
        Check("整张卡片在屏幕内",
              r.MinX >= _screen.MinX - 0.5f && r.MaxX <= _screen.MaxX + 0.5f
              && r.MinY >= _screen.MinY - 0.5f && r.MaxY <= _screen.MaxY + 0.5f,
              $"({r.MinX:F0},{r.MinY:F0}) {r.MaxX - r.MinX:F0}×{r.MaxY - r.MinY:F0}");

        // ---- 命中分区 ----
        var s0 = CardSwatchRect(0);
        Check("命中第 1 个色片", CardHit((s0.MinX + s0.MaxX) * 0.5f, (s0.MinY + s0.MaxY) * 0.5f) == CardZoneSwatchBase);
        var s7 = CardSwatchRect(7);
        Check("命中第 8 个色片", CardHit((s7.MinX + s7.MaxX) * 0.5f, (s7.MinY + s7.MaxY) * 0.5f) == CardZoneSwatchBase + 7);
        var cb = CardBtnRect(0);
        Check("最右是关闭", CardHit((cb.MinX + cb.MaxX) * 0.5f, (cb.MinY + cb.MaxY) * 0.5f) == CardZoneClose);
        var pb = CardBtnRect(1);
        Check("左边是图钉", CardHit((pb.MinX + pb.MaxX) * 0.5f, (pb.MinY + pb.MaxY) * 0.5f) == CardZonePin);
        var ps = PenSlotRect(2);
        Check("命中第 3 支笔", CardHit((ps.MinX + ps.MaxX) * 0.5f, (ps.MinY + ps.MaxY) * 0.5f) == CardZonePenBase + 2);
        var w2 = CardWidthPresetRect(2);
        Check("命中第 3 档粗细", CardHit((w2.MinX + w2.MaxX) * 0.5f, (w2.MinY + w2.MaxY) * 0.5f) == CardZoneWidthBase + 2);
        var d2 = CardDashRect(2);
        Check("命中第 3 档线型", CardHit((d2.MinX + d2.MaxX) * 0.5f, (d2.MinY + d2.MaxY) * 0.5f) == CardZoneDashBase + 2);

        // ---- 布局：4×2 网格 / 48 见方 / 内容不出卡片 ----
        {
            var a = CardSwatchRect(0);
            var b = CardSwatchRect(3);
            var c = CardSwatchRect(4);
            Check("色片是 4×2 网格（第 4 个换行）",
                  MathF.Abs(a.MinY - b.MinY) < 0.01f && c.MinY > a.MaxY - 0.01f,
                  $"第1行 y={a.MinY:F0}，第2行 y={c.MinY:F0}");
            Check("色片 48×48",
                  MathF.Abs((a.MaxX - a.MinX) - Tokens.CardSwatch) < 0.01f
                  && MathF.Abs((a.MaxY - a.MinY) - Tokens.CardSwatch) < 0.01f,
                  $"{a.MaxX - a.MinX:F0}×{a.MaxY - a.MinY:F0}");
            bool inside = true;
            bool Inside(RectF o, RectF i) =>
                i.MinX >= o.MinX - 0.01f && i.MaxX <= o.MaxX + 0.01f
                && i.MinY >= o.MinY - 0.01f && i.MaxY <= o.MaxY + 0.01f;
            for (int i = 0; i < PenSwatchCountForCard; i++) inside &= Inside(r, CardSwatchRect(i));
            for (int i = 0; i < Tokens.CardWidthCount; i++) inside &= Inside(r, CardWidthPresetRect(i));
            for (int i = 0; i < PenShelfCount; i++) inside &= Inside(r, PenSlotRect(i));
            for (int i = 0; i < 3; i++) inside &= Inside(r, CardDashRect(i));
            Check("色片 / 粗细 / 笔槽 / 线型都落在卡片里", inside, "");
        }

        return (pass, fail);
    }
    /// <summary>激光卡片：8 色 + 5 档粗细（颜色是自己的，不跟笔共用）。</summary>
    private (int Pass, int Fail) CardLaserSelfTest()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-30} {detail}");
        }

        CardResetForTest();
        _host.Commands.SetTool(Tool.Laser);
        SelectBandCellForTest(5);
        OpenBandCard();
        SetExpandForTest(1f);

        var r = CardRect();
        Check("激光卡片：8 色 + 一行粗细（高 212）",
              CardSwatchCount == 8 && MathF.Abs((r.MaxY - r.MinY) - 212f) < 0.5f,
              $"色片 {CardSwatchCount}，高 {r.MaxY - r.MinY:F0}");

        var penBefore = _host.State.Color;
        int target = _host.State.LaserSwatchSelected == 1 ? 2 : 1;
        var sw = CardSwatchRect(target);
        CardPointerDown((sw.MinX + sw.MaxX) * 0.5f, (sw.MinY + sw.MaxY) * 0.5f, false);
        var lasers = _host.State.LaserSwatchColors;
        var want = lasers != null && target < lasers.Length ? lasers[target] : default;
        Check("激光卡片点色片：只改激光色、笔色不动",
              SameColor(_host.State.LaserColor, want)
              && _host.State.LaserSwatchSelected == target
              && SameColor(_host.State.Color, penBefore),
              $"激光 {_host.State.LaserColor}，笔 {_host.State.Color}");

        // 再点同一个色片 = 打开激光自己的取色板（和画笔同手感）。
        CardPointerDown((sw.MinX + sw.MaxX) * 0.5f, (sw.MinY + sw.MaxY) * 0.5f, false);
        Check("激光卡片再点已选色片：打开**激光自己的**取色板",
              PenPickerOpenForTest && PenPickerLaserForTest,
              $"取色板={PenPickerOpenForTest} 激光={PenPickerLaserForTest}");
        ClosePenColorPicker();

        var w4 = CardWidthPresetRect(4);
        CardPointerDown((w4.MinX + w4.MaxX) * 0.5f, (w4.MinY + w4.MaxY) * 0.5f, false);
        Check("激光粗细：第 5 档",
              MathF.Abs(_host.State.Width - CardWidthPresetValue(4)) < 0.01f,
              $"宽度 {_host.State.Width:F1}");

        CloseBandCard();
        _host.Commands.SetTool(Tool.Pen);
        SelectBandCellForTest(3);
        CardResetForTest();
        return (pass, fail);
    }

    /// <summary>选择卡片：模式 2 段 + 动作 3 个，没有图钉。</summary>
    private (int Pass, int Fail) CardSelectSelfTest()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-30} {detail}");
        }

        CardResetForTest();
        _host.Commands.SetTool(Tool.Marquee);
        SelectBandCellForTest(8);
        OpenBandCard();
        SetExpandForTest(1f);

        var r = CardRect();
        Check("选择卡片：无标题栏，两行（模式 + 动作），高 116",
              CardSwatchCount == 0 && MathF.Abs((r.MaxY - r.MinY) - 116f) < 0.5f,
              $"色片 {CardSwatchCount}，高 {r.MaxY - r.MinY:F0}");
        Check("选择卡片不提供图钉", !CardHasPin);
        Check("选择卡片无标题栏", !CardHasTitle);

        var mode0 = CardSelectModeRectForTest(0);
        var mode1 = CardSelectModeRectForTest(1);
        Check("命中「矩形 / 套索」两段",
              CardHit((mode0.MinX + mode0.MaxX) * 0.5f, (mode0.MinY + mode0.MaxY) * 0.5f) == CardZoneSelectModeBase
              && CardHit((mode1.MinX + mode1.MaxX) * 0.5f, (mode1.MinY + mode1.MaxY) * 0.5f) == CardZoneSelectModeBase + 1);

        CardPointerDown((mode1.MinX + mode1.MaxX) * 0.5f, (mode1.MinY + mode1.MaxY) * 0.5f, false);
        Check("点「套索」：选择模式切换", _host.State.SelectMode == SelectMode.Lasso,
              $"模式 {_host.State.SelectMode}");
        CardPointerDown((mode0.MinX + mode0.MaxX) * 0.5f, (mode0.MinY + mode0.MaxY) * 0.5f, false);
        Check("点「矩形」：选择模式切回", _host.State.SelectMode == SelectMode.Rect,
              $"模式 {_host.State.SelectMode}");

        bool actionsHit = true;
        for (int i = 0; i < 3; i++)
        {
            var a = CardSelectActionRectForTest(i);
            actionsHit &= CardHit((a.MinX + a.MaxX) * 0.5f, (a.MinY + a.MaxY) * 0.5f)
                          == CardZoneSelectActionBase + i;
        }
        Check("命中「全选 / 复制 / 粘贴」三个动作", actionsHit);

        CloseBandCard();
        _host.Commands.SetTool(Tool.Pen);
        SelectBandCellForTest(3);
        CardResetForTest();
        return (pass, fail);
    }

    /// <summary>截屏卡片：无标题栏，一行「截图 / 隐窗截图 / 全屏截图」，没有粘贴和图钉。</summary>
    private (int Pass, int Fail) CardCaptureSelfTest()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-30} {detail}");
        }

        CardResetForTest();
        _host.Commands.SetTool(Tool.Capture);
        SelectBandCellForTest(9);
        OpenBandCard();
        SetExpandForTest(1f);

        var r = CardRect();
        Check("截屏卡片：无标题栏，一行 3 段，高 64",
              CardSwatchCount == 0 && MathF.Abs((r.MaxY - r.MinY) - 64f) < 0.5f,
              $"色片 {CardSwatchCount}，高 {r.MaxY - r.MinY:F0}");
        Check("截屏卡片不提供图钉", !CardHasPin);
        Check("截屏卡片无标题栏", !CardHasTitle);

        var seg0 = CardCaptureSegRectForTest(0);
        var seg1 = CardCaptureSegRectForTest(1);
        var seg2 = CardCaptureSegRectForTest(2);
        Check("命中「截图 / 隐窗截图 / 全屏截图」三格",
              CardHit((seg0.MinX + seg0.MaxX) * 0.5f, (seg0.MinY + seg0.MaxY) * 0.5f) == CardZoneCaptureSegBase
              && CardHit((seg1.MinX + seg1.MaxX) * 0.5f, (seg1.MinY + seg1.MaxY) * 0.5f) == CardZoneCaptureSegBase + 1
              && CardHit((seg2.MinX + seg2.MaxX) * 0.5f, (seg2.MinY + seg2.MaxY) * 0.5f) == CardZoneCaptureSegBase + 2);
        Check("三段等宽、同一行",
              MathF.Abs((seg0.MaxX - seg0.MinX) - (seg2.MaxX - seg2.MinX)) < 0.5f
              && MathF.Abs(seg0.MinY - seg2.MinY) < 0.5f
              && seg1.MinX > seg0.MaxX - 1f && seg2.MinX > seg1.MaxX - 1f,
              $"段宽 {seg0.MaxX - seg0.MinX:F0}");

        CloseBandCard();
        _host.Commands.SetTool(Tool.Pen);
        SelectBandCellForTest(3);
        CardResetForTest();
        return (pass, fail);
    }

    /// <summary>橡皮卡片：一行「像素 / 整笔」＋ 5 档大小，没有图钉。</summary>
    private (int Pass, int Fail) CardEraserSelfTest()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-30} {detail}");
        }

        CardResetForTest();
        _host.Commands.SetTool(Tool.PixelEraser);
        SelectBandCellForTest(6);
        OpenBandCard();
        SetExpandForTest(1f);

        var r = CardRect();
        Check("橡皮卡片：无标题栏，一行类型 + 大小，高 64",
              CardSwatchCount == 0 && MathF.Abs((r.MaxY - r.MinY) - 64f) < 0.5f,
              $"色片 {CardSwatchCount}，高 {r.MaxY - r.MinY:F0}");
        Check("橡皮卡片不提供图钉", !CardHasPin);
        Check("橡皮卡片无标题栏", !CardHasTitle);

        var seg0 = CardEraserSegRectForTest(0);
        var seg1 = CardEraserSegRectForTest(1);
        Check("命中「像素 / 整笔」两段",
              CardHit((seg0.MinX + seg0.MaxX) * 0.5f, (seg0.MinY + seg0.MaxY) * 0.5f) == CardZoneEraserSegBase
              && CardHit((seg1.MinX + seg1.MaxX) * 0.5f, (seg1.MinY + seg1.MaxY) * 0.5f) == CardZoneEraserSegBase + 1);

        CardPointerDown((seg1.MinX + seg1.MaxX) * 0.5f, (seg1.MinY + seg1.MaxY) * 0.5f, false);
        Check("点「整笔」：工具切成整笔橡皮", _host.State.Tool == Tool.Eraser,
              $"工具 {_host.State.Tool}");
        CardPointerDown((seg0.MinX + seg0.MaxX) * 0.5f, (seg0.MinY + seg0.MaxY) * 0.5f, false);
        Check("点「像素」：工具切成像素橡皮", _host.State.Tool == Tool.PixelEraser,
              $"工具 {_host.State.Tool}");

        var size4 = CardEraserSizeRectForTest(4);
        CardPointerDown((size4.MinX + size4.MaxX) * 0.5f, (size4.MinY + size4.MaxY) * 0.5f, false);
        Check("点第 5 档大小：宽度到最粗",
              MathF.Abs(_host.State.Width - CardWidthPresetValue(4)) < 0.01f,
              $"宽度 {_host.State.Width:F1}");

        CloseBandCard();
        _host.Commands.SetTool(Tool.Pen);
        SelectBandCellForTest(3);
        CardResetForTest();
        return (pass, fail);
    }

    /// <summary>文本卡片：8 色 + 5 档字号（文字色与笔色是两套独立状态）。</summary>
    private (int Pass, int Fail) CardTextSelfTest()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-30} {detail}");
        }

        CardResetForTest();
        _host.Commands.SetTool(Tool.Text);
        SelectBandCellForTest(7);
        OpenBandCard();
        SetExpandForTest(1f);

        var r = CardRect();
        Check("文本卡片：8 色 + 一行字号（高 212）",
              CardSwatchCount == 8 && MathF.Abs((r.MaxY - r.MinY) - 212f) < 0.5f,
              $"色片 {CardSwatchCount}，高 {r.MaxY - r.MinY:F0}");
        Check("文本卡片带图钉", CardHasPin);

        int target = 4;
        var texts = _host.State.TextSwatchColors;
        var want = texts != null && target < texts.Length ? texts[target] : default;
        var sw = CardSwatchRect(target);
        CardPointerDown((sw.MinX + sw.MaxX) * 0.5f, (sw.MinY + sw.MaxY) * 0.5f, false);
        Check("点文本色片：换默认文字色",
              SameColor(_host.State.TextColor, want), $"当前 {_host.State.TextColor}");

        var f4 = CardWidthPresetRect(4);
        CardPointerDown((f4.MinX + f4.MaxX) * 0.5f, (f4.MinY + f4.MaxY) * 0.5f, false);
        Check("文字号：第 5 档",
              MathF.Abs(_host.State.TextFontSize - CardWidthPresetValue(4)) < 0.01f,
              $"字号 {_host.State.TextFontSize:F0}");

        CloseBandCard();
        _host.Commands.SetTool(Tool.Pen);
        SelectBandCellForTest(3);
        CardResetForTest();
        return (pass, fail);
    }

    /// <summary>荧光笔卡片：8 色 / 5 档粗细 / 5 档浓度。</summary>
    private (int Pass, int Fail) CardHighlighterSelfTest()
    {
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail = "")
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"  {(ok ? "通过" : "失败")}  {name,-30} {detail}");
        }

        CardResetForTest();
        _host.Commands.SetTool(Tool.Highlighter);
        SelectBandCellForTest(4);
        OpenBandCard();
        SetExpandForTest(1f);

        Check("荧光笔卡片：8 个色片", CardSwatchCount == 8, $"色片 {CardSwatchCount}");
        var sw = CardSwatchRect(5);
        CardPointerDown((sw.MinX + sw.MaxX) * 0.5f, (sw.MinY + sw.MaxY) * 0.5f, false);
        var hlCols = _host.State.HighlighterSwatchColors;
        Check("点荧光紫：选中第 6 个色位",
              _host.State.HighlighterSwatchSelected == 5
              && hlCols != null && SameColor(_host.State.PaletteBase, hlCols[5]),
              $"槽 {_host.State.HighlighterSwatchSelected}");

        var w4 = CardWidthPresetRect(4);
        CardPointerDown((w4.MinX + w4.MaxX) * 0.5f, (w4.MinY + w4.MaxY) * 0.5f, false);
        Check("荧光笔粗细：第 5 档",
              MathF.Abs(_host.State.Width - CardWidthPresetValue(4)) < 0.01f,
              $"宽度 {_host.State.Width:F1}");

        var op1 = CardOpacityRect(1);
        CardPointerDown((op1.MinX + op1.MaxX) * 0.5f, (op1.MinY + op1.MaxY) * 0.5f, false);
        int op = _host.State.HighlighterSwatchOpacity != null
                 && _host.State.HighlighterSwatchOpacity.Length > 5
                 ? _host.State.HighlighterSwatchOpacity[5] : -1;
        Check("荧光笔浓度：第 2 档", op == 1, $"档 {op}");

        // 再点已选中的色片：打开取色板（和笔卡同一套），确认锚在卡片上方
        CardPointerDown((sw.MinX + sw.MaxX) * 0.5f, (sw.MinY + sw.MaxY) * 0.5f, false);
        Check("荧光笔卡片再点已选色片：打开取色板", _penPickerOpen, $"取色板 = {_penPickerOpen}");
        var pr = PenPickerRect();
        var cr = CardRect();
        Check("荧光笔取色板贴在卡片上方",
              pr.MaxY <= cr.MinY + 0.5f, $"取色板底 {pr.MaxY:F0}，卡片顶 {cr.MinY:F0}");
        CloseCardOverlaysForTest();

        CloseBandCard();
        _host.Commands.SetTool(Tool.Pen);
        SelectBandCellForTest(3);
        CardResetForTest();
        return (pass, fail);
    }

    /// <summary>
    /// `--cardstacktest`：多张卡片独立锁定 / 独立位置 / 穿透恢复 / 关闭解除图钉 / 重启复位。
    /// </summary>
    internal int CardStackSelfTest()
    {
        var c = new CardStackChecks();
        void Check(string name, bool ok, string detail = "") => c.Check(name, ok, detail);
        int savedCtx = _cardCtx;

        CardResetForTest();
        _host.Commands.SetTool(Tool.Pen);
        SelectBandCellForTest(3);
        PrepareFrame();

        // 笔卡锁定 + 橡皮卡单独开
        OpenBandCardForCellForTest(3);
        EnsureCard(3).Pinned = true;
        ToggleBandCard(3);   // 锁定卡点自己的工具格：保持
        Check("锁定笔卡点笔格：保持不关", CardOpenForCellForTest(3) && CardPinnedForCellForTest(3));
        _host.Commands.SetTool(Tool.PixelEraser);
        SelectBandCellForTest(6);
        PrepareFrame();
        OpenBandCardForCellForTest(6);
        Check("锁定笔卡：仍开着且锁定", CardOpenForCellForTest(3) && CardPinnedForCellForTest(3));
        Check("橡皮卡：单独开、不锁定", CardOpenForCellForTest(6) && !CardPinnedForCellForTest(6));

        // 位置独立
        var penState = EnsureCard(3);
        penState.HasCustomPos = true;
        penState.Pos = new Vector2(100f, 100f);
        BandCardSession.SetPos(3, penState.Pos);
        var erState = EnsureCard(6);
        erState.HasCustomPos = true;
        erState.Pos = new Vector2(400f, 100f);
        BandCardSession.SetPos(6, erState.Pos);
        Check("位置独立：笔卡 100 / 橡皮 400",
              MathF.Abs(CardRectForCellForTest(3).MinX - 100f) < 1.5f
              && MathF.Abs(CardRectForCellForTest(6).MinX - 400f) < 1.5f,
              $"笔 {CardRectForCellForTest(3).MinX:F0}，橡皮 {CardRectForCellForTest(6).MinX:F0}");

        // 工具栏被拖走：拖过的卡留在绝对位置
        SetAnchorForTest(new Vector2(300f, 300f));
        PrepareFrame();
        Check("工具栏移动：拖过的卡不跟随",
              MathF.Abs(CardRectForCellForTest(3).MinX - 100f) < 1.5f
              && MathF.Abs(CardRectForCellForTest(6).MinX - 400f) < 1.5f,
              $"笔 {CardRectForCellForTest(3).MinX:F0}，橡皮 {CardRectForCellForTest(6).MinX:F0}");
        SetAnchorForTest(null);
        PrepareFrame();

        // 多张锁定卡：笔 + 荧光笔可同时开，最后开的在上面
        OpenBandCardForCellForTest(4);
        EnsureCard(4).Pinned = true;
        EnsureCard(4).HasCustomPos = true;
        EnsureCard(4).Pos = new Vector2(700f, 100f);
        BandCardSession.SetPos(4, EnsureCard(4).Pos);
        PrepareFrame();
        Check("多张锁定卡同时开", CardOpenForCellForTest(3) && CardPinnedForCellForTest(3)
              && CardOpenForCellForTest(4) && CardPinnedForCellForTest(4));
        Check("最后开的在最上面", CardState(4).Z > CardState(3).Z,
              $"笔 Z={CardState(3).Z}，荧光 Z={CardState(4).Z}");
        // 收掉荧光笔，后面继续用笔 + 橡皮
        _cardCtx = 4;
        var hlClose = CardBtnRect(0);
        _cardCtx = savedCtx;
        CardPointerDown((hlClose.MinX + hlClose.MaxX) * 0.5f, (hlClose.MinY + hlClose.MaxY) * 0.5f, false);
        Check("荧光笔 X 关闭后解除锁定", !CardOpenForCellForTest(4) && !CardPinnedForCellForTest(4));

        CardStackVisibilitySelfTest(c);

        CardResetForTest();
        ClosePenColorPicker();
        CloseTextFontMenu();
        Console.WriteLine($"  cardstacktest: {c.Pass} 通过 / {c.Fail} 失败");
        return c.Fail == 0 ? 0 : 1;
    }

    /// <summary>多卡自检下半段：内容控件切工具 / 穿透与贴边恢复 / 关闭解钉 / 位置记忆。</summary>
    private void CardStackVisibilitySelfTest(CardStackChecks c)
    {
        int savedCtx = _cardCtx;

        // 点锁定笔卡的粗细：切回笔，橡皮临时卡关闭，笔卡还在
        savedCtx = _cardCtx;
        _cardCtx = 3;
        var w4 = CardWidthPresetRect(4);
        _cardCtx = savedCtx;
        CardPointerDown((w4.MinX + w4.MaxX) * 0.5f, (w4.MinY + w4.MaxY) * 0.5f, false);
        PrepareFrame();
        c.Check("点锁定笔卡粗细：切回笔", _host.State.Tool == Tool.Pen);
        c.Check("点锁定笔卡粗细：橡皮临时卡关闭", !CardOpenForCellForTest(6));
        c.Check("点锁定笔卡粗细：笔卡仍锁定", CardOpenForCellForTest(3) && CardPinnedForCellForTest(3));

        // 穿透：临时卡关、锁定卡保留但隐藏；退出后锁定卡恢复
        _host.Commands.SetTool(Tool.PixelEraser);
        SelectBandCellForTest(6);
        PrepareFrame();
        OpenBandCardForCellForTest(6);
        _host.Commands.SetPassThrough(true);
        PrepareFrame();
        c.Check("穿透：临时卡关闭", !CardOpenForCellForTest(6));
        c.Check("穿透：锁定卡状态保留", CardOpenForCellForTest(3) && CardPinnedForCellForTest(3));
        c.Check("穿透：卡片整体隐藏", CardsHiddenForTest);
        _host.Commands.SetPassThrough(false);
        PrepareFrame();
        c.Check("退出穿透：锁定卡恢复", CardOpenForCellForTest(3) && !CardsHiddenForTest);

        // 贴边隐藏：同穿透，锁定卡状态保留、暂时隐藏
        SetHideEnabledForTest(true);
        SetAnchorForTest(new Vector2(0f, _screen.MaxY - Tokens.BarHeight));
        ForcePeekForTest(0f);
        PrepareFrame();
        c.Check("贴边隐藏：卡片隐藏", CardsHiddenForTest);
        c.Check("贴边隐藏：锁定卡状态保留", CardOpenForCellForTest(3) && CardPinnedForCellForTest(3));
        SetHideEnabledForTest(false);
        ForcePeekForTest(1f);
        SetAnchorForTest(null);
        PrepareFrame();
        c.Check("拉回：锁定卡恢复", CardOpenForCellForTest(3) && !CardsHiddenForTest);

        // X 关闭 = 解除图钉
        savedCtx = _cardCtx;
        _cardCtx = 3;
        var close = CardBtnRect(0);
        _cardCtx = savedCtx;
        CardPointerDown((close.MinX + close.MaxX) * 0.5f, (close.MinY + close.MaxY) * 0.5f, false);
        c.Check("X 关闭：解除图钉",
              !CardOpenForCellForTest(3) && !CardPinnedForCellForTest(3));

        // 关闭后重开：位置保留（本次会话）
        CardPointerDown(10f, 10f, false); // 收尾
        OpenBandCardForCellForTest(3);
        c.Check("重开：回原位置",
              MathF.Abs(CardRectForCellForTest(3).MinX - 100f) < 1.5f,
              $"笔 {CardRectForCellForTest(3).MinX:F0}");

        // 模拟重启：位置清空，回默认
        ClearCardSessionForTest();
        CardResetForTest();
        _host.Commands.SetTool(Tool.Pen);
        SelectBandCellForTest(3);
        PrepareFrame();
        OpenBandCardForCellForTest(3);
        c.Check("重启后：位置回默认（不是 100）",
              MathF.Abs(CardRectForCellForTest(3).MinX - 100f) > 20f,
              $"笔 {CardRectForCellForTest(3).MinX:F0}");
    }

    // 自检 / 出图出口在 FullUi.BandCard.Hit.cs（保持本文件 <800 行）。
}