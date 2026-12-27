using InkEngine;

namespace InkTeach;

/// <summary>
/// 相机（ViewScale / ViewOffsetX / ViewOffsetY）的坐标换算。
///
/// 阶段 1 的硬约束：**ViewScale 恒为 1**，所以先钉住"屏幕↔画布往返一致"，
/// 再顺手验一遍缩放公式本身（用临时实例，不改产品默认值）。
/// </summary>
internal static class UnitTestsCamera
{
    [UnitTest]
    internal static void Camera_Helpers_RoundTrip_At_Scale1()
    {
        var e = new InkEngine.InkEngine { ViewScale = 1f };

        // 代表值：0 / 整屏偏移 / 小数偏移 / 负屏（多显示器在 primary 上方）
        var offsets = new[] { 0f, -1800f, 37.5f, -5231.25f };
        var values = new[] { 0f, 1f, -960f, 1919.5f, 123456.75f };

        foreach (float offset in offsets)
        {
            e.ViewOffsetY = offset;
            e.ViewOffsetX = 0f;
            foreach (float v in values)
            {
                // scale 1 + offsetX 0 时 X 必须原样通过
                Check.Near(v, e.ScreenToCanvasX(v), file: "ViewScale=1");
                Check.Near(v, e.CanvasToScreenX(v), file: "ViewScale=1");

                float canvasY = e.ScreenToCanvasY(v);
                Check.Near(v - offset, canvasY, file: "ViewScale=1");
                Check.Near(v, e.CanvasToScreenY(canvasY), file: "ViewScale=1 round-trip");
            }
        }

        // ref 版本必须和单值版本同一套（输入第一跳就用它）
        float x = 640f, y = 480f;
        e.ViewOffsetY = -120f;
        e.ViewOffsetX = 0f;
        e.ScreenToCanvas(ref x, ref y);
        Check.Near(640f, x, file: "ScreenToCanvas");
        Check.Near(600f, y, file: "ScreenToCanvas");
    }

    [UnitTest]
    internal static void Camera_Helpers_ScaleFormula_IsSymmetric()
    {
        var e = new InkEngine.InkEngine { ViewScale = 1.25f, ViewOffsetX = -100f, ViewOffsetY = -1800f };

        foreach (float cx in new[] { -500f, 0f, 960f, 4321.5f })
        {
            float sx = e.CanvasToScreenX(cx);
            Check.Near(cx * 1.25f - 100f, sx, file: "CanvasToScreenX");
            Check.Near(cx, e.ScreenToCanvasX(sx), file: "ScreenToCanvasX round-trip");
        }
        foreach (float cy in new[] { -500f, 0f, 1080f, 9876.25f })
        {
            float sy = e.CanvasToScreenY(cy);
            Check.Near(cy * 1.25f - 1800f, sy, file: "CanvasToScreenY");
            Check.Near(cy, e.ScreenToCanvasY(sy), file: "ScreenToCanvasY round-trip");
        }
    }

    [UnitTest]
    internal static void DocPanFling_FastFlick_CoastsAndDecays_SlowDragDoesNot()
    {
        var f = new DocPanFling();

        // 1. 快甩：起惯性 + 限幅不超过 UiTouchFling.MaxVelocity + 指数衰减至停
        f.Begin(0.0);
        f.Sample(15f, 45f, 16.0);
        f.Sample(15f, 45f, 32.0);
        f.Sample(15f, 45f, 48.0);
        Check.True(f.Release(52.0, allowX: true), "快甩必须起惯性");
        Check.True(f.Active, "惯性应激活");
        float launchSpeed = MathF.Sqrt(f.Vx * f.Vx + f.Vy * f.Vy);
        Check.True(launchSpeed <= UiTouchFling.MaxVelocity + 1e-4f, "初速度必须受 MaxVelocity 限制");

        double t = 52.0;
        float prevSpeed = launchSpeed;
        int steps = 0;
        while (f.Step(t += 16.0, out float dx, out float dy))
        {
            float curSpeed = MathF.Sqrt(f.Vx * f.Vx + f.Vy * f.Vy);
            Check.True(curSpeed < prevSpeed, "惯性速度必须单调衰减");
            Check.True(dx > 0f && dy > 0f, "步进位移方向应与初速度一致");
            prevSpeed = curSpeed;
            steps++;
            if (steps > 200) throw new Exception("惯性未在预期帧数内衰减停止");
        }
        Check.True(steps > 0, "快甩至少滑行 1 帧");
        Check.True(!f.Active, "衰减到阈值以下必须停止");

        // 2. 慢拖不起惯性
        f.Begin(1000.0);
        f.Sample(0.5f, 1.0f, 1020.0);
        f.Sample(0.5f, 1.0f, 1060.0);
        Check.True(!f.Release(1070.0, allowX: true), "慢拖不应起惯性");
        Check.True(!f.Active, "慢拖后不应激活");

        // 3. 停手 >120ms 再松手不起惯性
        f.Begin(2000.0);
        f.Sample(20f, 40f, 2016.0);
        f.Sample(20f, 40f, 2032.0);
        Check.True(!f.Release(2160.0, allowX: true), "停住超过 120ms 松手不应起惯性");
        Check.True(!f.Active, "停顿后不应激活");

        // 4. allowX=false 时 X 严格为 0
        f.Begin(3000.0);
        f.Sample(30f, 25f, 3016.0);
        f.Sample(30f, 25f, 3032.0);
        Check.True(f.Release(3040.0, allowX: false), "纵向快甩 allowX=false 仍应起惯性");
        Check.Near(0f, f.Vx, 1e-6f);
        Check.True(f.Step(3056.0, out float stepX, out float stepY), "allowX=false 步进应有效");
        Check.Near(0f, stepX, 1e-6f);
        Check.True(stepY > 0f, "allowX=false 仅 Y 应有位移");

        // 5. 撞边即停：单轴撞边清空该轴，双轴都停时惯性退出
        f.Begin(4000.0);
        f.Sample(20f, 20f, 4016.0);
        f.Sample(20f, 20f, 4032.0);
        Check.True(f.Release(4040.0, allowX: true), "准备双轴惯性");
        f.ClampStoppedAxes(stoppedX: true, stoppedY: false);
        Check.Near(0f, f.Vx, 1e-6f);
        Check.True(f.Active, "仅 X 撞边时 Y 惯性应继续");
        f.ClampStoppedAxes(stoppedX: false, stoppedY: true);
        Check.Near(0f, f.Vy, 1e-6f);
        Check.True(!f.Active, "双轴都撞边时必须停掉惯性");
    }

    [UnitTest]
    internal static void TouchGestures_ZoomedOut_UsesScreenCoordsForPairDistAndPath()
    {
        var tg = new TouchGestures { Enabled = true };

        // 50% 缩放：画布间距 600 (> PairMaxLogical 420)，但屏幕间距 300 (<= 420)
        var v1 = tg.Down(1, x: 200f, y: 200f, sizePx: 0f, nowMs: 100.0, dpi: 1f, screenX: 100f, screenY: 100f);
        var v2 = tg.Down(2, x: 800f, y: 200f, sizePx: 0f, nowMs: 110.0, dpi: 1f, screenX: 400f, screenY: 100f);
        Check.Equal(TouchVerdict.Write, v1);
        Check.Equal(TouchVerdict.Gesture2, v2);

        // 路径累加：画布位移 20px，屏幕位移 5px -> Path 必须按屏幕位移累计为 5px
        tg.Reset();
        tg.Down(1, x: 200f, y: 200f, sizePx: 0f, nowMs: 200.0, dpi: 1f, screenX: 100f, screenY: 100f);
        tg.Move(1, x: 220f, y: 200f, dpi: 1f, screenX: 105f, screenY: 100f);
        Check.Equal(1, tg.Views.Count);
        Check.Near(5f, tg.Views[0].Path, 0.001f);
        Check.True(!tg.Views[0].Moved, "屏幕仅移动 5px 不应触发 Moved");
    }

    [UnitTest]
    internal static void DocPan_PenHotkey_ExitsHandModeWithoutCyclingColor()
    {
        var e = new InkEngine.InkEngine();
        e.DocView.Open(
            new List<DocPages.Spec> { new() { OutW = 800, OutH = 600, Source = "mem.pdf" } },
            "mem", 400f, 0f, 24f);
        e.Tool = Tool.Pen;
        e.DocPanMode = true;
        int swatchBefore = e.PenSwatchSelected;

        e.RunActionForTest(KeyAction.ToolPen);

        Check.True(!e.DocPanMode, "在手掌模式下按画笔快捷键必须退出手掌模式");
        Check.Equal(Tool.Pen, e.Tool);
        Check.Equal(swatchBefore, e.PenSwatchSelected);
    }

    [UnitTest]
    internal static void BoardSwitch_ResetsZoomTo100_AndRestoresDocZoom()
    {
        var e = new InkEngine.InkEngine();
        e.DocView.Open(
            new List<DocPages.Spec> { new() { OutW = 1200, OutH = 1600, Source = "mem.pdf" } },
            "mem", 600f, 0f, 24f);
        e.ViewScale = 2f;
        e.DocZoom = 2f;
        e.ViewOffsetX = -120f;

        // 切进白板：白板必须回到 100%、横向偏移归零（不受 PDF 放大影响）。
        e.SetBoardFromUi(true);
        Check.True(e.BoardOn, "白板应已打开");
        Check.Near(1f, e.ViewScale, 0.001f, file: "进白板-缩放归100%");
        Check.Near(0f, e.ViewOffsetX, 0.001f, file: "进白板-横向归零");

        // 白板有独立缩放（方案 A）：白板开着时缩放只动白板相机，不影响关板后文档恢复的倍率。
        e.SetDocZoomFromUi(1.5f);
        Check.Near(1.5f, e.ViewScale, 0.001f, file: "白板中缩放只改白板相机");

        // 关白板回 PDF：恢复离开前的 200% 倍率。
        e.SetBoardFromUi(false);
        Check.True(!e.BoardOn, "白板应已关闭");
        Check.Near(2f, e.ViewScale, 0.001f, file: "回PDF-恢复200%");
    }

    [UnitTest]
    internal static void BoardPan_At100Pct_AllowsVerticalAndLocksHorizontal_At200Pct_AllowsBounded2D()
    {
        var e = new InkEngine.InkEngine
        {
            _virtualX = 0,
            _virtualY = 0,
            _virtualW = 1920,
            _virtualH = 1080,
        };

        // 进白板 → 添加一笔墨迹 → 开拖动工具（和用户操作同一条入口）。
        e.SetBoardFromUi(true);
        Check.True(e.BoardOn, "白板应已打开");
        var stroke = new Stroke
        {
            Tool = Tool.Pen,
            Color = new Vortice.Mathematics.Color4(0.12f, 0.12f, 0.14f, 1f),
            Width = 4f,
        };
        for (int i = 0; i <= 16; i++) stroke.AddPoint(240f + i * 24f, 320f + i * 12f, 1f, i);
        e.Doc.AddStroke(stroke);
        e.Doc.InvalidateAll();
        e.ToggleDocPanFromUi();
        Check.True(e.DocPanMode, "白板拖动工具应已打开");

        // 100%：上下拖动必须真的移动，左右拖动仍然锁死为 0。
        e.JumpCameraTo(-400f);
        Check.Near(-400f, e.ViewOffsetY, 0.5f, file: "100%起始偏移");
        Check.True(e.TryBeginDocPanPress(500f, 500f), "100%应能按下拖动");
        e.DocPanDragForTest(500f, 300f);                // 向上拖 200
        Check.Near(-600f, e.ViewOffsetY, 0.5f, file: "100%向上拖动ViewOffsetY应移动");
        Check.Near(0f, e.ViewOffsetX, 0.001f, file: "100%向上拖动横向锁0");
        e.DocPanDragForTest(820f, 520f);                // 向右 320 + 向下 220
        Check.Near(-380f, e.ViewOffsetY, 0.5f, file: "100%向下拖动ViewOffsetY应移动");
        Check.Near(0f, e.ViewOffsetX, 0.001f, file: "100%左右拖动横向必须严格锁0");
        e.DocPanDragForTest(820f, 680f);                // 继续向下 160
        Check.Near(-220f, e.ViewOffsetY, 0.5f, file: "100%连续向下拖动仍有效");
        Check.True(e.ViewOffsetY > -600f && e.ViewOffsetY < -200f, "100%纵向偏移应随拖动变化");
        Check.Near(0f, e.ViewOffsetX, 0.001f, file: "100%拖动后横向仍锁0");
        e.DocPanReleaseForTest();

        // 放大到 200%：X + Y 都能拖，且严格夹在当前白板屏宽内。
        e.SetDocZoomFromUi(2f);
        Check.Near(2f, e.ViewScale, 0.001f, file: "白板应放大到200%");
        const float minX = -1920f, maxX = 0f;
        e.ViewOffsetX = -800f;
        e.ViewOffsetY = -300f;
        float beforeX = e.ViewOffsetX, beforeY = e.ViewOffsetY;
        Check.True(e.TryBeginDocPanPress(500f, 500f), "200%应能按下拖动");
        e.DocPanDragForTest(700f, 420f);                 // 向右 200 + 向上 80
        Check.True(e.ViewOffsetX != beforeX, "200%横向拖拽应移动");
        Check.True(e.ViewOffsetY != beforeY, "200%纵向拖拽应移动");
        Check.True(e.ViewOffsetX >= minX - 0.01f && e.ViewOffsetX <= maxX + 0.01f,
            $"200%横向拖拽必须夹在屏宽内，实际 {e.ViewOffsetX}");
        e.DocPanDragForTest(10000f, 10000f);             // 撞右/下边界
        Check.Near(maxX, e.ViewOffsetX, 0.01f, file: "200%横向应夹在屏宽右边界");
        e.DocPanDragForTest(-10000f, -10000f);           // 撞左/上边界
        Check.Near(minX, e.ViewOffsetX, 0.01f, file: "200%横向应夹在屏宽左边界");

        // 回到 100%：横向必须自动归 0。
        e.SetDocZoomFromUi(1f);
        Check.Near(1f, e.ViewScale, 0.001f, file: "白板应缩回100%");
        Check.Near(0f, e.ViewOffsetX, 0.001f, file: "缩回100%横向必须归0");
        Check.True(e.TryBeginDocPanPress(500f, 500f), "缩回100%仍应能按下拖动");
        e.DocPanDragForTest(900f, 600f);
        Check.Near(0f, e.ViewOffsetX, 0.001f, file: "缩回100%后左右拖仍锁0");
    }

    [UnitTest]
    internal static void Camera_BoardPlanA_BoundsAndReset()
    {
        var e = new InkEngine.InkEngine
        {
            _virtualX = 0,
            _virtualY = 0,
            _virtualW = 1920,
            _virtualH = 1080,
        };
        e.SetBoardFromUi(true);
        Check.True(e.BoardOn, "白板应已打开");
        e.ViewScale = 1f;
        e.ViewOffsetX = 0f;
        e.ViewOffsetY = 0f;
        e.DocPanMode = true;

        // 100%：两指平移不得把横向画面拖出 / 飘走，必须严格锁 0。
        e.DocPanByTouch(300f, 0f);
        Check.Near(0f, e.ViewOffsetX, 0.001f, file: "白板100%两指平移横向必须锁0");
        Check.True(e.TryBeginDocPanPress(500f, 500f), "白板100%应能按下");
        e.DocPanDragForTest(800f, 500f);
        Check.Near(0f, e.ViewOffsetX, 0.001f, file: "白板100%手掌拖动不得左右乱飘");
        e.DocPanReleaseForTest();
        Check.True(!e.DocPanFlingActive, "白板100%松手不应起惯性滑移");

        // 放大到 200%：允许在当前白板屏宽度内平移，边界夹取不飘到 ±40000。
        e.SetDocZoomFromUi(2f);
        Check.Near(2f, e.ViewScale, 0.001f, file: "白板应放大到200%");
        const float minX = -1920f, maxX = 0f;
        Check.True(e.ViewOffsetX >= minX - 0.01f && e.ViewOffsetX <= maxX + 0.01f,
            $"200% 初始偏移应在屏宽内，实际 {e.ViewOffsetX}");
        float zoomedX = e.ViewOffsetX;
        Check.True(e.TryBeginDocPanPress(500f, 500f), "白板200%应能按下");
        e.DocPanDragForTest(600f, 500f);
        Check.True(e.ViewOffsetX != zoomedX, "200% 应允许横向平移");
        Check.True(e.ViewOffsetX >= minX - 0.01f && e.ViewOffsetX <= maxX + 0.01f,
            $"200% 平移应夹在屏宽内，实际 {e.ViewOffsetX}");
        e.DocPanDragForTest(10000f, 500f);
        Check.Near(maxX, e.ViewOffsetX, 0.01f, file: "放大后右移应被夹到屏左边界");
        e.DocPanDragForTest(-10000f, 500f);
        Check.Near(minX, e.ViewOffsetX, 0.01f, file: "放大后左移应被夹到屏右边界");
        e.DocPanReleaseForTest();

        // 从 200% 缩回 100%：横向自动归 0 回正。
        e.SetDocZoomFromUi(1f);
        Check.Near(1f, e.ViewScale, 0.001f, file: "白板应缩回100%");
        Check.Near(0f, e.ViewOffsetX, 0.001f, file: "白板缩回100%横向必须归0回正");
    }

    [UnitTest]
    internal static void TouchGestureRules_SnapPinchAndDesktopFlipGuard()
    {
        // 100% 磁吸吸附（滞回）：进入 [0.95,1.05] 吸附 1.0；吸附态 [0.92,1.08] 保持；超出才脱离。
        bool snapped = false;
        Check.Near(0.94f, TouchZoomSnap.Apply(0.94f, ref snapped), 1e-5f);
        Check.True(!snapped, "0.94 不在吸附带");
        Check.Near(1f, TouchZoomSnap.Apply(0.97f, ref snapped), 1e-5f);
        Check.True(snapped, "0.97 进入 100% 吸附");
        Check.Near(1f, TouchZoomSnap.Apply(1.07f, ref snapped), 1e-5f);
        Check.True(snapped, "吸附态 1.07 仍在滞回带内保持 100%");
        Check.Near(1f, TouchZoomSnap.Apply(0.93f, ref snapped), 1e-5f);
        Check.True(snapped, "吸附态 0.93 仍在滞回带内保持 100%");
        Check.Near(1.09f, TouchZoomSnap.Apply(1.09f, ref snapped), 1e-5f);
        Check.True(!snapped, "超过 1.08 脱离吸附");
        Check.Near(0.91f, TouchZoomSnap.Apply(0.91f, ref snapped), 1e-5f);
        Check.True(!snapped, "低于 0.92 且未吸附时保持原始值");
        // 再次进入吸附后向下脱离
        Check.Near(1f, TouchZoomSnap.Apply(1.02f, ref snapped), 1e-5f);
        Check.True(snapped);
        Check.Near(0.91f, TouchZoomSnap.Apply(0.91f, ref snapped), 1e-5f);
        Check.True(!snapped, "低于 0.92 脱离吸附");

        // 一指支点捏合（一指不动另一指收拢，midMove/change = 0.5）：旧 0.35 判据会漏，新判据必须判成捏合。
        var vA0 = System.Numerics.Vector2.Zero;
        var vB0 = new System.Numerics.Vector2(-100f, 0f);
        Check.True(TouchGestures.PinchSpanDominates(change: 100f, need: 24f, vA0, vB0, midMove: 50f),
            "单指支点捏合（比值 0.50）必须判成捏合");
        // 对称张开 / 收拢（点积 < 0）也判捏合。
        Check.True(TouchGestures.PinchSpanDominates(80f, 24f,
            new System.Numerics.Vector2(-40f, 0f), new System.Numerics.Vector2(40f, 0f), 0f),
            "两指反向运动判捏合");
        // 同向移动但距离基本不变：绝不能判成捏合。
        Check.True(!TouchGestures.PinchSpanDominates(0f, 24f,
            new System.Numerics.Vector2(30f, 0f), new System.Numerics.Vector2(30f, 0f), 30f),
            "同向平移（距离不变）不判捏合");
        // 点积 > 0 但中点位移占比 <= 0.72（一指慢一指快、距离仍显著增大）也判捏合。
        Check.True(TouchGestures.PinchSpanDominates(90f, 24f,
            new System.Numerics.Vector2(10f, 0f), new System.Numerics.Vector2(100f, 0f), 55f),
            "同向但距离显著变化（midMove 55 <= 90*0.72）判捏合");
        Check.True(!TouchGestures.PinchSpanDominates(20f, 24f, vA0, vB0, 50f),
            "距离变化未过门槛不判捏合");

        // 两指明显同向移动：平移/纵滑/横滑需要两指都明显在动且夹角不大。
        Check.True(TouchGestures.TwoFingersSameDirection(
            new System.Numerics.Vector2(30f, 0f), new System.Numerics.Vector2(32f, 5f)),
            "同向平行移动应识别为同向");
        Check.True(!TouchGestures.TwoFingersSameDirection(
            new System.Numerics.Vector2(-30f, 0f), new System.Numerics.Vector2(30f, 0f)),
            "反向捏合不是同向移动");
        Check.True(!TouchGestures.TwoFingersSameDirection(
            System.Numerics.Vector2.Zero, new System.Numerics.Vector2(30f, 0f)),
            "一指不动不是同向移动");

        // 桌面批注禁双指横滑翻页：白板/PPT/文档允许，桌面批注（全 false）禁止。
        Check.True(TouchGestures.AllowsHorizontalPageFlip(false, false, false) == false,
            "桌面批注必须禁止双指横滑翻页");
        Check.True(TouchGestures.AllowsHorizontalPageFlip(true, false, false), "白板允许翻页");
        Check.True(TouchGestures.AllowsHorizontalPageFlip(false, true, false), "PPT 允许翻页");
        Check.True(TouchGestures.AllowsHorizontalPageFlip(false, false, true), "文档允许翻页");
    }

    [UnitTest]
    internal static void DesktopAnnotation_ZoomIsCameraOnly_AndReturnsTo100KeepingOffsetY()
    {
        var e = new InkEngine.InkEngine
        {
            _virtualX = 0, _virtualY = 0, _virtualW = 1920, _virtualH = 1080,
        };
        // 桌面批注：非白板 / 非文档 / 非放映；先把纵向相机放低 300px。
        e.ViewOffsetY = -300f;
        e.ViewOffsetX = 40f;
        e.SetDocZoomFromUi(2f);
        Check.True(!e.DocView.IsOpen && !e.BoardOn, "仍是桌面批注（没开文档/白板）");
        Check.Near(2f, e.ViewScale, 1e-3f, file: "桌面批注可纯相机放大到 200%");
        Check.Near(2f, e.DocZoom, 1e-3f, file: "DocZoom 同步");
        // 放大后两指平移：X/Y 都允许动，且 X 夹在屏宽范围（-1920..0）。
        float ox0 = e.ViewOffsetX, oy0 = e.ViewOffsetY;
        e.DocPanByTouch(-80f, -60f);
        Check.True(MathF.Abs(e.ViewOffsetX - ox0) > 1f && MathF.Abs(e.ViewOffsetY - oy0) > 1f,
            $"放大后双指平移应同时改 X/Y（{ox0:F1}->{e.ViewOffsetX:F1}, {oy0:F1}->{e.ViewOffsetY:F1}）");
        Check.True(e.ViewOffsetX <= 0.01f && e.ViewOffsetX >= -1920f - 0.01f,
            $"桌面200%横向夹在屏宽内（{e.ViewOffsetX:F1}）");

        // 缩回 100%：横向必须归 0，纵向连续（不能突跳回页顶 0）。
        e.SetDocZoomFromUi(1f);
        Check.Near(1f, e.ViewScale, 1e-3f, file: "桌面批注缩回100%");
        Check.Near(0f, e.ViewOffsetX, 1e-3f, file: "缩回100%横向归0");
        Check.True(e.ViewOffsetY < -1f, $"缩回100%纵向保持连续不回顶（{e.ViewOffsetY:F1}）");

        // 从有偏移处放大再沿同一锚点缩回：纵向应还原到起始偏移（连续不突跳）。
        e.SetDocZoomFromUi(2f);
        e.SetDocZoomFromUi(1f);
        Check.Near(0f, e.ViewOffsetX, 1e-3f, file: "往返后横向仍归0");
        Check.True(e.ViewOffsetY <= -1f && e.ViewOffsetY >= -3000f,
            $"往返纵向不突跳回顶（{e.ViewOffsetY:F1}）");
    }
}
