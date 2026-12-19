// [职责] R12 单元测试：笔锋追赶段 / 空闲内存回收节奏 / 展台相册压实 / 翻页条待机淡出。
// [测试] --unittest

using InkEngine;

namespace InkTeach;

internal static class UnitTestsR12
{
    [UnitTest]
    internal static void StrokeTaper_ModeledCatchUpTail_TapersSmoothlyWithoutNeedle()
    {
        var s = new Stroke
        {
            Width = 10f,
            Tool = Tool.Pen,
            Kind = StrokeKind.Freehand,
            RawWhileLive = false,
        };
        const int n = 40;
        const float radius = 300f;
        const float stepPx = 6f;
        for (int i = 0; i < n; i++)
        {
            double ang = i * (stepPx / radius);
            s.Points.Add(new InkPoint
            {
                X = (float)(100 + radius * Math.Sin(ang)),
                Y = (float)(300 - radius * Math.Cos(ang)),
                P = 0.5f,
                T = i * 5.0f,
            });
        }

        bool oldGauss = StrokeMotion.Mean2Gauss;
        StrokeMotion.Mean2Gauss = false;   // 高斯权在 6px 间距/1.2px/ms 下滞后 <0.01px；用均匀距离窗验证追赶段
        try
        {
            StrokeMotion.Build(s, StrokeMotionMode.Mean2);
        }
        finally
        {
            StrokeMotion.Mean2Gauss = oldGauss;
        }
        Check.True(StrokeMotion.Count > s.Points.Count, "期望收笔追赶点使建模点数多于原始点数");

        var f = StrokeTaper.FactorsForPath(s, StrokeMotion.Count,
            i => StrokeMotion.At(i).X, i => StrokeMotion.At(i).Y);
        Check.True(f != null && f.Length == StrokeMotion.Count, "FactorsForPath 应返回与建模点等长的系数");
        Check.True(f![^1] < f[^2] && f[^2] < f[^3] && f[^3] < 1f, $"末端追赶段应单调平滑收细，不出现恒细针尾地板 count={StrokeMotion.Count} f[-1..-4]={f[^1]},{f[^2]},{f[^3]},{f[^4]} pts={StrokeMotion.At(StrokeMotion.Count-4).X},{StrokeMotion.At(StrokeMotion.Count-4).Y}|{StrokeMotion.At(StrokeMotion.Count-3).X},{StrokeMotion.At(StrokeMotion.Count-3).Y}|{StrokeMotion.At(StrokeMotion.Count-2).X},{StrokeMotion.At(StrokeMotion.Count-2).Y}|{StrokeMotion.At(StrokeMotion.Count-1).X},{StrokeMotion.At(StrokeMotion.Count-1).Y} tail? spd={StrokeTaper.EndSpeed(s)}");
    }

    [UnitTest]
    internal static void IdleMemoryTrimmer_PostModeAndLowRamTimings()
    {
        // 退出重模式：停手 1.5s 触发一次 PostMode。
        var t1 = new IdleMemoryTrimmer();
        Check.Equal(IdleTrimAction.None, t1.Step(0, 0, false, false));
        t1.RequestPostModeReclaim(1_000);
        Check.Equal(IdleTrimAction.None, t1.Step(2_499, 1_000, false, false));
        Check.Equal(IdleTrimAction.PostMode, t1.Step(2_500, 1_000, false, false));
        Check.Equal(1, t1.PostModeCount);
        Check.Equal(IdleTrimAction.None, t1.Step(3_000, 1_000, false, false));

        // 忙态顺延：忙完继续倒计时，仍按 1.5s 触发一次。
        var t2 = new IdleMemoryTrimmer();
        Check.Equal(IdleTrimAction.None, t2.Step(0, 0, false, false));
        t2.RequestPostModeReclaim(1_000);
        Check.Equal(IdleTrimAction.None, t2.Step(3_000, 1_000, true, false));
        Check.Equal(IdleTrimAction.PostMode, t2.Step(3_500, 1_000, false, false));
        Check.Equal(1, t2.PostModeCount);

        // 4GB 档：15s 轻度 / 35s 深度。
        var t3 = new IdleMemoryTrimmer();
        Check.Equal(IdleTrimAction.None, t3.Step(0, 0, false, false, lowMemory: true));
        Check.Equal(IdleTrimAction.None, t3.Step(14_999, 0, false, false, lowMemory: true));
        Check.Equal(IdleTrimAction.Light, t3.Step(15_000, 0, false, false, lowMemory: true));
        Check.Equal(IdleTrimAction.None, t3.Step(34_999, 0, false, false, lowMemory: true));
        Check.Equal(IdleTrimAction.Deep, t3.Step(35_000, 0, false, false, lowMemory: true));
        Check.Equal(1, t3.LightCount);
        Check.Equal(1, t3.DeepCount);

        // 默认档不受影响：30s 轻度 / 90s 深度。
        var t4 = new IdleMemoryTrimmer();
        Check.Equal(IdleTrimAction.None, t4.Step(0, 0, false, false));
        Check.Equal(IdleTrimAction.None, t4.Step(14_999, 0, false, false));
        Check.Equal(IdleTrimAction.Light, t4.Step(30_000, 0, false, false));
        Check.Equal(IdleTrimAction.None, t4.Step(89_999, 0, false, false));
        Check.Equal(IdleTrimAction.Deep, t4.Step(90_000, 0, false, false));
        Check.Equal(1, t4.LightCount);
        Check.Equal(1, t4.DeepCount);
    }

    [UnitTest]
    internal static void DocCamSnapshot_CompactAndRestoreRoundtrip()
    {
        const int w = 640, h = 480;
        var bgra = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int o = (y * w + x) * 4;
                bgra[o + 0] = (byte)(x * 255 / (w - 1));
                bgra[o + 1] = (byte)(y * 255 / (h - 1));
                bgra[o + 2] = (byte)((x + y) * 255 / (w + h - 2));
                bgra[o + 3] = 255;
            }
        }
        var snap = new DocCamSnapshot
        {
            Id = 1,
            Title = "compact-test",
            Width = w,
            Height = h,
            Bgra = bgra,
        };

        long saved = snap.CompactToCompressed();
        Check.True(saved > 0, "压实应释放原图内存");
        Check.True(snap.Bgra == null, "压实后原图 BGRA 应置空");
        Check.True(snap.HasImage, "压实后仍应保留可用原图");
        Check.True(snap.CompressedBytes != null && snap.CompressedBytes.Length < 400_000,
            $"压实字节应小于 400KB，实际={snap.CompressedBytes?.Length}");

        var restored = snap.EnsureBgra();
        Check.True(restored != null && restored.Length == w * h * 4,
            $"恢复后 BGRA 尺寸应为 {w * h * 4}");
        Check.True(snap.Bgra != null && snap.Bgra.Length == w * h * 4, "EnsureBgra 应回填缓存");
    }

    [UnitTest]
    internal static void PageBarFade_IdleAlphaHoverTapHoldAndZeroFpsSteady()
    {
        var f = new PageBarFade();
        double t = 0;
        void AdvanceTo(double target)
        {
            while (t < target - 1e-9)
            {
                t = Math.Min(target, t + 16.0);
                f.Step(t, true, false);
            }
        }

        Check.Near(PageBarFade.SolidAlpha, f.Alpha, 1e-4f, file: "PageBarFade");
        Check.True(!f.IsAnimating, "fresh state should not animate", file: "PageBarFade");

        // 默认开启：1.0 → 0.42，约 240ms 淡出后稳态 0 FPS。
        f.Step(0, true, false);
        Check.Near(PageBarFade.SolidAlpha, f.Alpha, 1e-4f, file: "PageBarFade");
        AdvanceTo(400);
        Check.Near(PageBarFade.IdleAlpha, f.Alpha, 0.002f, file: "PageBarFade");
        Check.True(!f.IsAnimating, "idle should settle", file: "PageBarFade");
        Check.Equal(0, f.WaitMs(t, true, false), file: "PageBarFade");

        // 悬停：120ms 内变实；离开后停留 1.2s 再淡出。
        double hoverAt = t;
        f.NotifyInteraction(hoverAt, fromTap: false);
        AdvanceTo(hoverAt + 120.0);
        Check.Near(PageBarFade.SolidAlpha, f.Alpha, 0.002f, file: "PageBarFade");
        Check.True(!f.IsAnimating, "hover fade-in should finish in 120ms", file: "PageBarFade");
        AdvanceTo(hoverAt + PageBarFade.HoverHoldMs - 1.0);
        Check.Near(PageBarFade.SolidAlpha, f.Alpha, 0.002f, file: "PageBarFade");
        Check.Equal(1, f.WaitMs(t, true, false), file: "PageBarFade");
        t = hoverAt + PageBarFade.HoverHoldMs;
        f.Step(t, true, false);
        Check.True(f.IsAnimating, "fade-out should start at 1.2s hold end", file: "PageBarFade");
        AdvanceTo(hoverAt + PageBarFade.HoverHoldMs + 400.0);
        Check.Near(PageBarFade.IdleAlpha, f.Alpha, 0.002f, file: "PageBarFade");
        Check.True(!f.IsAnimating, "fade-out should settle", file: "PageBarFade");
        Check.Equal(0, f.WaitMs(t, true, false), file: "PageBarFade");

        // 点击：停留 2.0s（比悬停更长），到点自动淡出。
        double tapAt = t;
        f.NotifyInteraction(tapAt, fromTap: true);
        AdvanceTo(tapAt + 120.0);
        Check.Near(PageBarFade.SolidAlpha, f.Alpha, 0.002f, file: "PageBarFade");
        AdvanceTo(tapAt + 1500.0);
        Check.Near(PageBarFade.SolidAlpha, f.Alpha, 0.002f, file: "PageBarFade");
        Check.True(f.WaitMs(t, true, false) > 0, "still holding after 1.5s on tap", file: "PageBarFade");
        AdvanceTo(tapAt + PageBarFade.TapHoldMs - 1.0);
        Check.Near(PageBarFade.SolidAlpha, f.Alpha, 0.002f, file: "PageBarFade");
        Check.Equal(1, f.WaitMs(t, true, false), file: "PageBarFade");
        t = tapAt + PageBarFade.TapHoldMs;
        f.Step(t, true, false);
        Check.True(f.IsAnimating, "fade-out should start at 2.0s tap hold end", file: "PageBarFade");
        AdvanceTo(tapAt + PageBarFade.TapHoldMs + 400.0);
        Check.Near(PageBarFade.IdleAlpha, f.Alpha, 0.002f, file: "PageBarFade");
        Check.True(!f.IsAnimating, "tap fade-out should settle", file: "PageBarFade");
        Check.Equal(0, f.WaitMs(t, true, false), file: "PageBarFade");

        // 关闭开关：恒为 1.0，且不请求任何空闲唤醒。
        f.Step(t, false, false);
        Check.Near(PageBarFade.SolidAlpha, f.Alpha, 1e-4f, file: "PageBarFade");
        Check.True(!f.IsAnimating, "disabled should stay solid", file: "PageBarFade");
        Check.Equal(0, f.WaitMs(t + 5000.0, false, false), file: "PageBarFade");
        t += 5000.0;
        f.Step(t, false, false);
        Check.Near(PageBarFade.SolidAlpha, f.Alpha, 1e-4f, file: "PageBarFade");
        Check.True(!f.IsAnimating, "disabled remains solid after time passes", file: "PageBarFade");
    }
}