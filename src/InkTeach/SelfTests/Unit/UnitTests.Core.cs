// [职责] L1 纯逻辑单元测试：序列化 / 编辑动作 / 几何包围盒 / 原子写盘。
// [测试] --unittest
using System.Numerics;
using InkEngine;
using Vortice.Mathematics;

namespace InkTeach;

/// <summary>
/// 第一批 L1 纯逻辑测试：不建窗口、不碰 D2D、不读写用户目录。
/// 只覆盖“改坏了单元测试能立刻报”的纯函数/纯数据层。
/// </summary>
internal static class UnitTestsCore
{
    private static Stroke MakeStroke(int points = 4, float width = 2f)
    {
        var s = new Stroke
        {
            Tool = Tool.Pen,
            Kind = StrokeKind.Freehand,
            Color = new Color4(1f, 0.2f, 0.3f, 1f),
            Width = width,
        };
        for (int i = 0; i < points; i++)
            s.Points.Add(new InkPoint { X = i * 10, Y = i * 5, P = 0.5f, T = i * 8 });
        return s;
    }

    [UnitTest]
    internal static void Serializer_RoundTrip_PreservesCountAndColor()
    {
        var src = MakeStroke(4);
        src.Id = 42;
        byte[] blob = InkSerializer.SaveStrokes(new[] { src });
        var back = InkSerializer.LoadStrokes(blob, out int maxId);

        Check.Equal(1, back.Count, file: "InkSerializer");
        Check.Equal(4, back[0].Points.Count, file: "InkSerializer");
        Check.Near(src.Color.R, back[0].Color.R, file: "InkSerializer");
        Check.Near(src.Color.G, back[0].Color.G, file: "InkSerializer");
        Check.Equal(42, maxId, file: "InkSerializer");
    }

    [UnitTest]
    internal static void EditAction_AddStrokes_UndoRedo()
    {
        var doc = new InkDocument();
        var s = MakeStroke();
        var act = new AddStrokesAction();
        act.Strokes.Add(s);

        act.Redo(doc);
        Check.Equal(1, doc.Strokes.Count, file: "AddStrokesAction");
        act.Undo(doc);
        Check.Equal(0, doc.Strokes.Count, file: "AddStrokesAction");
        act.Redo(doc);
        Check.Equal(1, doc.Strokes.Count, file: "AddStrokesAction");
    }

    [UnitTest]
    internal static void UiScale_Snap_To_Nearest_Tier()
    {
        Check.Equal(1f, UiScalePresets.Snap(1.02f));
        Check.Equal(1.3f, UiScalePresets.Snap(1.27f));
        Check.Equal(0.8f, UiScalePresets.Snap(0.70f));
    }

    [UnitTest]
    internal static void CollectionFingerprint_SameContent_SameKey()
    {
        var a = MakeStroke(4);
        var b = MakeStroke(4);
        var c = MakeStroke(5);

        string fa = CollectionFingerprint.Of(new[] { a });
        string fb = CollectionFingerprint.Of(new[] { b });
        string fc = CollectionFingerprint.Of(new[] { c });

        Check.Equal(fa, fb, file: "CollectionFingerprint");
        Check.True(fa != fc, "different point count should change fingerprint", file: "CollectionFingerprint");
    }

    [UnitTest]
    internal static void Serializer_Format_Is_Stable()
    {
        var s = MakeStroke(3);
        s.Id = 7;
        byte[] blob = InkSerializer.SaveStrokes(new[] { s });
        string hash = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(blob));
        // Golden Master：格式一变就红。有意改格式时更新这一行并在 commit 说明原因。
        // 2026-12-23 v38：每条笔画末尾再追加抛物线静态动点 P 参数（ParabolaPointU，4 字节）。
        // 2026-12-23 v39：每条笔画末尾再追加抛物线静态定义图示开关（ParabolaShowDefinition，1 字节）。
        // 2026-12-23 v40：每条笔画末尾再追加双曲线焦点三角形 P 的支位（HyperbolaFocusPointBranch，1 字节）。
        // 2026-12-24 v41：每条笔画末尾再追加初等函数字段（FuncParam 4 字节 + FuncPointU 4 字节 + flags 1 字节）。
        // 2026-12-24 v42：每条笔画末尾再追加初等函数局部单位格距锁定值（FuncUnitLocal，4 字节）。
        // 2026-12-24 v43：每条笔画末尾再追加初等函数第二/第三参数（FuncParamB 4 字节 + FuncParamC 4 字节）。
        // 2026-12-24 v44：每条笔画末尾再追加通用定义域区间（FuncShowInterval 1 字节 + FuncIntervalA/B 8 字节）。
        // 2026-12-24 v45：每条笔画末尾再追加三角函数周期数（TrigPeriods 1 字节）+ 坐标系 X 轴延展（TrigAxesExtendX 4 字节）
        // + 阶段 2 预留四线对比开关（FuncShowFourCompare 1 字节）。
        // 2026-12-24 v46：每条笔画末尾再追加初等函数四向视野负半宽/半高（FuncNegHalfX/Y 8 字节）
        // + 阶段 C 预留纵向平移（FuncParamD 4 字节）。
        // 2026-12-25 v47：每条笔画末尾再追加通用动切线开关（FuncShowTangent 1 字节）+ 切点横坐标（FuncTangentX 4 字节）。
        // 2026-12-26 v48：仅 StrokeKind.CustomFunc 在末尾追加表达式字符串；其它笔画零额外字节，这里只头版本号变了。
        // 2026-12-26 v49：每条笔画末尾追加 1 字节通用图像变换标志（恒等时仅此 1 字节）。
        // 2026-12-29 v50：仅 StrokeKind.CustomFunc 追加含参字段 13 字节；其它笔画零额外字节，这里只头版本号变了。
        Check.Equal("90A44EDCBC5E6E06FF095B42BE7245DAC06961FFAA0B3E94836342BDE4FD4226",
            hash, file: "InkSerializer");
    }

    // ---- raw 补点分段校准（关 ink 快写乱画的回归哨兵）------------------------

    [UnitTest]
    internal static void RawInputSegmentBuffer_AheadOfPointer_NoBackwardAndKeepsTail()
    {
        var buf = new RawInputSegmentBuffer();
        var output = new List<(float X, float Y, double TimeMs)>();

        // WM_INPUT 超前 1 包：指针消息只走到 100，raw 已经报到了 150。
        buf.Add(50f, 0f, 1);
        buf.Add(50f, 0f, 2);
        buf.Add(50f, 0f, 3);

        int n = buf.EmitBetween(0f, 0f, 0, 100f, 0f, 10, 3f, output);
        Check.Equal(1, n, file: "RawInputSegmentBuffer");
        Check.Near(50f, output[0].X, file: "RawInputSegmentBuffer");
        Check.Near(0f, output[0].Y, file: "RawInputSegmentBuffer");
        Check.True(output[0].X <= 100f, "emitted point must not overshoot the segment end",
            file: "RawInputSegmentBuffer");
        // 第 3 包（超前那一包）留给下一段，不能丢也不能提前画。
        Check.Equal(1, buf.Count, file: "RawInputSegmentBuffer");

        int n2 = buf.EmitBetween(100f, 0f, 10, 200f, 0f, 20, 3f, output);
        Check.Equal(1, n2, file: "RawInputSegmentBuffer");
        Check.Near(150f, output[0].X, file: "RawInputSegmentBuffer");
        Check.True(output[0].TimeMs >= 10, "next segment timestamps must not go backward",
            file: "RawInputSegmentBuffer");
        Check.Equal(0, buf.Count, file: "RawInputSegmentBuffer");
    }

    [UnitTest]
    internal static void RawInputSegmentBuffer_RejectsNoiseAndBackwardPoints()
    {
        var buf = new RawInputSegmentBuffer();
        var output = new List<(float X, float Y, double TimeMs)>();

        // 横向 100px 的一段里掺了垂直 80px 的噪点，另有一条倒退的报。
        buf.Add(20f, 0f, 1);
        buf.Add(20f, -80f, 2);
        buf.Add(20f, 0f, 3);
        buf.Add(-40f, 0f, 4);
        buf.Add(80f, 0f, 5);

        int n = buf.EmitBetween(0f, 0f, 0, 100f, 0f, 10, 3f, output);
        Check.Equal(1, n, file: "RawInputSegmentBuffer");
        Check.Near(20f, output[0].X, file: "RawInputSegmentBuffer");
        Check.Near(0f, output[0].Y, file: "RawInputSegmentBuffer");
        for (int i = 1; i < n; i++)
            Check.True(output[i].TimeMs >= output[i - 1].TimeMs,
                "timestamps must be monotonic", file: "RawInputSegmentBuffer");
        Check.Equal(0, buf.Count, file: "RawInputSegmentBuffer");
    }

    [UnitTest]
    internal static void RawInputSegmentBuffer_ScaleMismatch_DoesNotOvershoot()
    {
        var output = new List<(float X, float Y, double TimeMs)>();

        // 0.5x 比例偏差：raw 报的位移比指针消息少一半，累计会冲过终点 1.5 倍。
        var slow = new RawInputSegmentBuffer();
        for (int i = 0; i < 6; i++) slow.Add(25f, 0f, i);
        slow.EmitBetween(0f, 0f, 0, 100f, 0f, 60, 3f, output);
        Check.True(output.Count > 0, "half-scale segment should still emit", file: "RawInputSegmentBuffer");
        for (int i = 0; i < output.Count; i++)
        {
            Check.True(output[i].X >= 0f && output[i].X <= 100f,
                "emitted point must stay inside [start, end]", file: "RawInputSegmentBuffer");
            if (i > 0) Check.True(output[i].X > output[i - 1].X,
                "emitted points must move forward", file: "RawInputSegmentBuffer");
        }

        // 2x 比例偏差：超前的余量必须留给下一段，而不是冲出终点再被拉回来。
        var fast = new RawInputSegmentBuffer();
        for (int i = 0; i < 4; i++) fast.Add(50f, 0f, i);
        fast.EmitBetween(0f, 0f, 0, 100f, 0f, 10, 3f, output);
        for (int i = 0; i < output.Count; i++)
            Check.True(output[i].X <= 100f, "double-scale must not overshoot",
                file: "RawInputSegmentBuffer");
        fast.EmitBetween(100f, 0f, 10, 200f, 0f, 20, 3f, output);
        for (int i = 0; i < output.Count; i++)
            Check.True(output[i].X >= 100f && output[i].X <= 200f,
                "tail must be emitted inside the next segment", file: "RawInputSegmentBuffer");
    }

    // ---- 截图框选条：四颗按钮的布局 / 贴到白板的落图位置 ----------------------

    [UnitTest]
    internal static void CaptureButtons_FourButtons_OrderAndClampedInViewport()
    {
        // 视口 (0,0)..(1600,900)，框在右下角：按钮必须整体夹回视口内、且仍是
        // 左→右 cancel < save < toBoard < ok、四颗等宽等距。
        var vp = new RectF { MinX = 0f, MinY = 0f, MaxX = 1600f, MaxY = 900f };
        InkEngine.InkEngine.ComputeCaptureButtons(vp, 1200f, 700f, 1590f, 890f,
                                                  96f, 30f, 8f,
                                                  out var cancel, out var save, out var toBoard, out var ok);

        Check.True(cancel.MaxX <= save.MinX && save.MaxX <= toBoard.MinX && toBoard.MaxX <= ok.MinX,
                   "从左到右必须 cancel < save < toBoard < ok", file: "ComputeCaptureButtons");
        Check.Near(96f, cancel.MaxX - cancel.MinX, 0.001f, file: "按钮宽");
        Check.Near(8f, save.MinX - cancel.MaxX, 0.001f, file: "间距 1");
        Check.Near(8f, toBoard.MinX - save.MaxX, 0.001f, file: "间距 2");
        Check.Near(8f, ok.MinX - toBoard.MaxX, 0.001f, file: "间距 3");
        Check.True(ok.MaxX <= vp.MaxX - 3.9f, "最后一颗不能出右边", file: "ComputeCaptureButtons");
        Check.True(ok.MaxY <= vp.MaxY - 3.9f, "按钮不能出底边", file: "ComputeCaptureButtons");
        Check.True(cancel.MinY >= vp.MinY, "按钮不能出顶边", file: "ComputeCaptureButtons");
        // 下方放不下 → 翻到框上方
        Check.True(ok.MaxY <= 700f, "下方放不下时应翻到框上方", file: "ComputeCaptureButtons");

        // 框在左上角、下方放得下：按钮贴框下面，且不越过框的左缘太多
        InkEngine.InkEngine.ComputeCaptureButtons(vp, 100f, 100f, 400f, 260f,
                                                  96f, 30f, 8f,
                                                  out var c2, out var s2, out var b2, out var o2);
        Check.True(MathF.Abs(c2.MinY - 268f) < 0.001f, "放得下时按钮贴在框下方 gap 处", file: "ComputeCaptureButtons");
        Check.True(o2.MaxX - c2.MinX < vp.MaxX, "四颗按钮不超视口", file: "ComputeCaptureButtons");
    }

    [UnitTest]
    internal static void BoardCapturePlacement_NormalAndTall_TopCenteredWithWriteSpace()
    {
        var vp = new RectF { MinX = 0f, MinY = 0f, MaxX = 1600f, MaxY = 900f };

        // 普通单题 300×200（dpi 1、画布 100%）：1:1、水平居中、只留顶部距。
        var normal = InkEngine.InkEngine.ComputeBoardCapturePlacement(vp, 300f, 200f, 1f, 1f);
        Check.Near(1f, normal.Scale, 0.001f, file: "普通题应 1:1");
        Check.Near(48f, normal.Y, 0.001f, file: "顶部留距");
        Check.Near((1600f - 300f) * 0.5f, normal.X, 0.5f, file: "水平居中");

        // 超高题目 300×2000：缩到 55% 视口高以内，下方仍留作答空白。
        var tall = InkEngine.InkEngine.ComputeBoardCapturePlacement(vp, 300f, 2000f, 1f, 1f);
        float drawnH = 2000f * tall.Scale;
        Check.True(drawnH <= 900f * 0.55f - 48f + 0.5f, "超高题必须缩进 55% 视口高", file: "贴白板");
        Check.True(tall.Scale < 1f, "超高题要缩小", file: "贴白板");
        Check.True(tall.Y + drawnH <= 900f * 0.55f + 1f, "上半屏放题", file: "贴白板");
        Check.True(900f - (tall.Y + drawnH) >= 900f * 0.44f, "下方至少留 ~45% 作答区", file: "贴白板");
        Check.Near((1600f - 300f * tall.Scale) * 0.5f, tall.X, 0.5f, file: "缩小后仍水平居中");
    }

    // ---- 呼出盘色带轮切：重复色不能打转（2026-11-23 修的真 bug）-------------------

    [UnitTest]
    internal static void RadialBandStep_DuplicateColors_VisitsEverySlot()
    {
        // 用户实测的色带：红 / 黑 / 红 / 白 / 红 / 蓝（3 个红）。
        Color4 red = new(1f, 0f, 0f, 1f);
        Color4 black = new(0f, 0f, 0f, 1f);
        Color4 white = new(1f, 1f, 1f, 1f);
        Color4 blue = new(0f, 0f, 1f, 1f);
        var band = new[] { red, black, red, white, red, blue };

        // 正向：0 → 1(黑) → 2(红) → 3(白) → 4(红) → 5(蓝) → 0(红)
        int slot = 0;
        var forward = new List<int>();
        for (int i = 0; i < band.Length; i++)
        {
            slot = InkEngine.InkEngine.StepPenBandIndex(band, slot, band[slot], +1);
            forward.Add(slot);
        }
        Check.Equal("1,2,3,4,5,0", string.Join(',', forward), file: "RadialBandStep");

        // 反向：0 → 5(蓝) → 4(红) → 3(白) → 2(红) → 1(黑) → 0(红)
        slot = 0;
        var backward = new List<int>();
        for (int i = 0; i < band.Length; i++)
        {
            slot = InkEngine.InkEngine.StepPenBandIndex(band, slot, band[slot], -1);
            backward.Add(slot);
        }
        Check.Equal("5,4,3,2,1,0", string.Join(',', backward), file: "RadialBandStep");
    }

    [UnitTest]
    internal static void RadialBandStep_FallsBackWhenSlotUnusable()
    {
        Color4 red = new(1f, 0f, 0f, 1f);
        Color4 black = new(0f, 0f, 0f, 1f);
        Color4 white = new(1f, 1f, 1f, 1f);
        Color4 blue = new(0f, 0f, 1f, 1f);
        Color4 green = new(0f, 1f, 0f, 1f);
        var band = new[] { red, black, red, white, red, blue };

        // 没有选中槽位（-1）：按颜色回退到首个相近色（槽 2 的红 → 命中槽 0），再正向挪一格。
        Check.Equal(1, InkEngine.InkEngine.StepPenBandIndex(band, -1, band[2], +1), file: "RadialBandStep");
        // 槽位越界（99）也走同一条回退。
        Check.Equal(1, InkEngine.InkEngine.StepPenBandIndex(band, 99, band[2], +1), file: "RadialBandStep");

        // 槽位和颜色脱节（槽 3 是白，当前色却是蓝）：不能信槽位，改按颜色找到槽 5，再正向到 0。
        Check.Equal(0, InkEngine.InkEngine.StepPenBandIndex(band, 3, blue, +1), file: "RadialBandStep");
        Check.Equal(4, InkEngine.InkEngine.StepPenBandIndex(band, 3, blue, -1), file: "RadialBandStep");

        // 当前色不在色带里：正向从第一格开始、反向从最后一格开始（旧语义）。
        Check.Equal(0, InkEngine.InkEngine.StepPenBandIndex(band, -1, green, +1), file: "RadialBandStep");
        Check.Equal(5, InkEngine.InkEngine.StepPenBandIndex(band, -1, green, -1), file: "RadialBandStep");

        // 空色带不能除零、不能抛。
        Check.Equal(0, InkEngine.InkEngine.StepPenBandIndex(Array.Empty<Color4>(), 0, red, +1),
            file: "RadialBandStep");
    }

    [UnitTest]
    internal static void DocColorInvert_PreservesHue_And_SoftensBlackWhite()
    {
        static (int B, int G, int R, int A) One(byte b, byte g, byte r, byte a = 255)
        {
            var buf = new byte[] { b, g, r, a };
            InkEngine.DocColorInvert.ApplyInPlace(buf);
            return (buf[0], buf[1], buf[2], buf[3]);
        }

        // 纯白 → 护眼底 #1A1C20（B=32, G=28, R=26）；alpha 原样。
        var white = One(255, 255, 255);
        Check.Equal(32, white.B, file: "白→底 B");
        Check.Equal(28, white.G, file: "白→底 G");
        Check.Equal(26, white.R, file: "白→底 R");
        Check.Equal(255, white.A, file: "alpha 不动");

        // 纯黑 → 护眼字 #E8EAED（B=237, G=234, R=232）。
        var black = One(0, 0, 0);
        Check.Equal(237, black.B, file: "黑→字 B");
        Check.Equal(234, black.G, file: "黑→字 G");
        Check.Equal(232, black.R, file: "黑→字 R");

        // 纯红 / 纯蓝：色相、饱和度不变（明度反转对它们 delta = 0），仍以本色为主。
        var red = One(0, 0, 255);
        Check.True(red.R > 200 && red.G < 40 && red.B < 40,
                   $"纯红必须还是红：({red.R},{red.G},{red.B})", file: "保色反色");
        var blue = One(255, 0, 0);
        Check.True(blue.B > 200 && blue.R < 40 && blue.G < 40,
                   $"纯蓝必须还是蓝：({blue.R},{blue.G},{blue.B})", file: "保色反色");

        // byteCount 之外一个字节都不许动（补丁缓冲是单槽复用的，尾巴上是上一块的数据）。
        var tail = new byte[8] { 255, 255, 255, 255, 7, 8, 9, 10 };
        InkEngine.DocColorInvert.ApplyInPlace(tail, 4);
        Check.Equal((byte)7, tail[4], file: "越界 4");
        Check.Equal((byte)8, tail[5], file: "越界 5");
        Check.Equal((byte)9, tail[6], file: "越界 6");
        Check.Equal((byte)10, tail[7], file: "越界 7");

        // 非 4 倍数 / null 不能抛（尾巴按半像素丢弃）。
        InkEngine.DocColorInvert.ApplyInPlace(new byte[3], 3);
        InkEngine.DocColorInvert.ApplyInPlace(null);
    }

    // ---- 锁定对象不参与框选 / 套索 / 全选，也不与未锁定对象混选（2026-12-03）----

    /// <summary>造一条水平线段（自由笔迹），已入册。</summary>
    private static Stroke DocLine(InkDocument doc, float x0, float y, float x1, bool locked = false)
    {
        var s = new Stroke
        {
            Tool = Tool.Pen, Kind = StrokeKind.Freehand,
            Color = new Color4(0f, 0f, 0f, 1f), Width = 4f, Locked = locked,
        };
        s.AddPoint(x0, y, 1f, 0);
        s.AddPoint(x1, y, 1f, 8);
        doc.AddStroke(s);
        return s;
    }

    [UnitTest]
    internal static void LockedObjects_ExcludedFromMarqueeLasso_AndNeverMixedInSelection()
    {
        var doc = new InkDocument();
        // 先放未锁定那条，再放锁定那条：锁定对象在 Z 序更上面，两张都在 (150,150)，
        // 才能真正验证"锁定在上面时也不遮挡下面的未锁定对象"。
        var free = DocLine(doc, 100f, 150f, 200f);
        var locked = DocLine(doc, 100f, 150f, 200f, locked: true);
        // 另一条未锁定的，用来验"两条未锁定可以正常加选"。
        var free2 = DocLine(doc, 400f, 150f, 500f);
        // 单独一条锁定的，验"该处没有未锁定对象时点得中"。
        var loneLocked = DocLine(doc, 600f, 600f, 700f, locked: true);

        // ---- 框选：只选未锁定的两条 ----
        doc.ApplyMarquee(new RectF { MinX = 50f, MinY = 100f, MaxX = 550f, MaxY = 200f });
        Check.Equal(2, doc.Selected.Count, file: "锁定-框选");
        Check.True(!doc.Selected.Contains(locked), "锁定对象不能进框选", file: "锁定-框选");

        // ---- 套索：同样只选未锁定的 ----
        var path = new List<System.Numerics.Vector2>
        {
            new(50f, 100f), new(550f, 100f), new(550f, 200f), new(50f, 200f),
        };
        var visible = new RectF { MinX = 0f, MinY = 0f, MaxX = 1600f, MaxY = 900f };
        int lassoed = doc.ApplyLasso(path, visible, 8f);
        Check.Equal(2, lassoed, file: "锁定-套索");
        Check.True(!doc.Selected.Contains(locked), "锁定对象不能进套索", file: "锁定-套索");

        // ---- 点选：锁定与未锁定重叠时，优先命中未锁定的 ----
        Check.True(ReferenceEquals(free, doc.HitObjectAt(150f, 150f, 6f)),
                   "重叠处必须优先命中未锁定对象", file: "锁定-点选");

        // ---- 直接点锁定对象（该处没有未锁定）→ 能单选，以便解锁 ----
        doc.Selected.Clear();
        var hitLone = doc.SelectAt(650f, 600f, 6f);
        Check.True(ReferenceEquals(loneLocked, hitLone), "单独锁定对象要能点中", file: "锁定-点选");
        Check.Equal(1, doc.Selected.Count, file: "锁定-点选");
        Check.True(doc.Selected.Contains(loneLocked), "点中的锁定对象要进选区", file: "锁定-点选");

        // ---- Shift 加选：绝不把锁定对象混进未锁定选区 ----
        doc.Selected.Clear();
        doc.Selected.Add(free);
        doc.SelectAt(650f, 600f, 6f, additive: true);
        Check.Equal(1, doc.Selected.Count, file: "锁定-加选");
        Check.True(doc.Selected.Contains(free) && !doc.Selected.Contains(loneLocked),
                   "未锁定选区里不能塞进锁定对象", file: "锁定-加选");

        // ---- 反过来：选区里只有锁定对象时加选未锁定 → 先清空，再只留未锁定 ----
        doc.Selected.Clear();
        doc.Selected.Add(loneLocked);
        doc.SelectAt(150f, 150f, 6f, additive: true);
        Check.Equal(1, doc.Selected.Count, file: "锁定-加选2");
        Check.True(doc.Selected.Contains(free) && !doc.Selected.Contains(loneLocked),
                   "锁定选区不能和未锁定对象混在一起", file: "锁定-加选2");

        // ---- 两条未锁定之间加选仍然正常（没被上面的规则误伤）----
        doc.SelectAt(450f, 150f, 6f, additive: true);
        Check.Equal(2, doc.Selected.Count, file: "锁定-加选3");
        Check.True(doc.Selected.Contains(free) && doc.Selected.Contains(free2),
                   "未锁定之间加选照常", file: "锁定-加选3");
    }

    // ---- Clone / 反序列化：压感保留 + 包围盒重算（2026-12-03）----

    [UnitTest]
    internal static void StrokeCloneAndDeserialize_PreservePressureAndRecomputeBounds()
    {
        // ① 压感标记要跟着 Clone 走（丢了就变成等宽描边）。
        var pen = new Stroke
        {
            Tool = Tool.Pen, Kind = StrokeKind.Freehand,
            Color = new Color4(0f, 0f, 0f, 1f), Width = 4f, HasPressure = true,
        };
        pen.AddPoint(10f, 10f, 0.3f, 0);
        pen.AddPoint(40f, 20f, 0.9f, 8);
        Check.True(pen.Clone().HasPressure, "Clone 必须保留 HasPressure", file: "Clone-压感");

        // ② 棱柱（六边形）：顶面顶点会伸到底面外接框之外，包围盒必须按真实顶点算。
        var prism = new Stroke
        {
            Tool = Tool.Pen, Kind = StrokeKind.Prism, PrismSides = 6,
            Color = new Color4(0f, 0f, 0f, 1f), Width = 3f,
        };
        prism.SetPrismBase(0f, 0f, 200f, 100f);
        prism.SetPrismApex(100f, -100f);
        prism.RecomputeBounds();
        float prismTop = prism.Bounds.MinY;
        Check.True(prismTop < -100f, "六棱柱顶面应当高过顶点控制点", file: "棱柱包围盒");

        var prismClone = prism.Clone();
        Check.Equal(6, prismClone.PrismSides, file: "Clone-棱柱");
        Check.Near(prismTop, prismClone.Bounds.MinY, 0.01f, file: "Clone-棱柱包围盒");

        // ③ 长方体：背面左上角不是控制点，反序列化后同样不能漏。
        var cuboid = new Stroke
        {
            Tool = Tool.Pen, Kind = StrokeKind.Cuboid,
            Color = new Color4(0f, 0f, 0f, 1f), Width = 3f,
        };
        cuboid.SetCuboidFront(300f, 300f, 500f, 400f);
        cuboid.SetCuboidDepth(560f, 340f);
        cuboid.RecomputeBounds();
        float cuboidTop = cuboid.Bounds.MinY;
        // 正面 300..400 高，深度 d=|300−340|=40 → 背面左上角 y = 300−40 = 260。
        Check.Near(260f, cuboidTop, 0.01f, file: "长方体包围盒");
        Check.Near(cuboidTop, cuboid.Clone().Bounds.MinY, 0.01f, file: "Clone-长方体包围盒");

        // ④ 存盘读回：Bounds 必须重算过（读回端以前只按控制点累加，顶部就少了）。
        byte[] blob = InkSerializer.SaveStrokes(new[] { prism, cuboid });
        var back = InkSerializer.LoadStrokes(blob, out _);
        Check.Equal(2, back.Count, file: "反序列化");
        var backPrism = back.Find(s => s.Kind == StrokeKind.Prism);
        var backCuboid = back.Find(s => s.Kind == StrokeKind.Cuboid);
        Check.True(backPrism != null && backCuboid != null, "两种图形都要读回来", file: "反序列化");
        if (backPrism != null)
            Check.Near(prismTop, backPrism.Bounds.MinY, 0.01f, file: "反序列化-棱柱包围盒");
        if (backCuboid != null)
            Check.Near(cuboidTop, backCuboid.Bounds.MinY, 0.01f, file: "反序列化-长方体包围盒");

        // ⑤ 放大后的自由笔迹：PaddedBounds 外扩半笔宽必须随 Transform 放大，避免顶部描边被裁。
        var scaledInk = new Stroke
        {
            Tool = Tool.Pen, Kind = StrokeKind.Freehand,
            Color = new Color4(0f, 0f, 0f, 1f), Width = 20f,
            Transform = System.Numerics.Matrix3x2.CreateScale(3f),
        };
        scaledInk.AddPoint(100f, 100f, 1f, 0);
        scaledInk.AddPoint(200f, 100f, 1f, 8);
        // 中心线在 y=300，放大 3 倍后半笔宽 = 30，加上 2px 余量 → MinY <= 268。
        Check.True(scaledInk.PaddedBounds.MinY <= 268.01f,
                   $"放大 3 倍的 20px 墨迹 PaddedBounds.MinY 应 <= 268（实际 {scaledInk.PaddedBounds.MinY:F2}）",
                   file: "放大墨迹包围盒");
    }

    // ---- 收藏贴图落点：顶部工具条 / 竖排工具条 / 超高内容 / 高DPI 都不许把顶部推出屏幕 ----

    [UnitTest]
    internal static void LibraryPlacement_DoesNotClipTop_WhenBarOnTopOrSideOrTallContent()
    {
        var vp = new RectF { MinX = 0f, MinY = 0f, MaxX = 1600f, MaxY = 900f };
        var screen = new RectF { MinX = 0f, MinY = 0f, MaxX = 1920f, MaxY = 1080f };
        static float Identity(float sy) => sy;

        // ① 工具条在顶部（横条）：按屏幕顶端落点，墨迹顶边必须夹到工具条下沿以下。
        var topBar = new RectF { MinX = 0f, MinY = 8f, MaxX = 1600f, MaxY = 64f };
        var boxTop = new RectF { MinX = 0f, MinY = 0f, MaxX = 100f, MaxY = 50f };
        var mTop = InkEngine.InkEngine.ComputeLibraryPlacementMatrix(
            boxTop, vp, screen, topBar, 1f, 1f, placementMode: false, x: 300f, y: 0f,
            screenToCanvasY: Identity);
        float topEdge = boxTop.MinY + mTop.M32;
        Check.True(topEdge >= topBar.MaxY - 0.01f, $"顶部工具条：墨迹顶边要压在条下面（{topEdge}）",
                   file: "收藏落点-顶部条");
        Check.True(topEdge >= vp.MinY, "顶部工具条：墨迹不能跑到屏幕上沿外", file: "收藏落点-顶部条");

        // ② 左侧竖排工具条：不压低 bottom，屏幕中部落点保持准确。
        var sideBar = new RectF { MinX = 8f, MinY = 100f, MaxX = 64f, MaxY = 700f };
        var boxSide = new RectF { MinX = 0f, MinY = 0f, MaxX = 100f, MaxY = 100f };
        var mSide = InkEngine.InkEngine.ComputeLibraryPlacementMatrix(
            boxSide, vp, screen, sideBar, 1f, 1f, placementMode: false, x: 800f, y: 450f,
            screenToCanvasY: Identity);
        Check.Near(450f, (boxSide.MinY + boxSide.MaxY) * 0.5f + mSide.M32, 0.01f,
                   file: "收藏落点-竖排条");

        // ③ 内容比可用高度还高：保住顶部在 top 以内，绝不把顶部推出屏幕上沿外。
        var boxTall = new RectF { MinX = 0f, MinY = 0f, MaxX = 200f, MaxY = 2000f };
        var mTall = InkEngine.InkEngine.ComputeLibraryPlacementMatrix(
            boxTall, vp, screen, RectF.Empty, 1f, 1f, placementMode: false, x: 800f, y: 900f,
            screenToCanvasY: Identity);
        float tallTop = boxTall.MinY + mTall.M32;
        Check.True(tallTop >= vp.MinY, $"超高内容：顶部不能被推出屏幕上沿（{tallTop}）",
                   file: "收藏落点-超高");
        Check.Near(8f, tallTop, 0.01f, file: "收藏落点-超高");

        // ④ 高 DPI（150%）：screen 与 ui 同为逻辑坐标（0..720），底部工具条不能被误判成顶部工具条。
        var vp150 = new RectF { MinX = 0f, MinY = 0f, MaxX = 1920f, MaxY = 1080f };
        var logical150 = new RectF { MinX = 0f, MinY = 0f, MaxX = 1280f, MaxY = 720f };
        var bottomBar150 = new RectF { MinX = 240f, MinY = 660f, MaxX = 1040f, MaxY = 712f };
        var boxSmall = new RectF { MinX = 0f, MinY = 0f, MaxX = 100f, MaxY = 100f };
        var m150 = InkEngine.InkEngine.ComputeLibraryPlacementMatrix(
            boxSmall, vp150, logical150, bottomBar150, uiUnit: 1.5f, viewScale: 1f,
            placementMode: false, x: 500f, y: 100f, screenToCanvasY: Identity);
        // 指针在 y=100（屏幕上部），底部工具条绝不能把 top 推到 712*1.5=1068 下面。
        Check.Near(100f, (boxSmall.MinY + boxSmall.MaxY) * 0.5f + m150.M32, 0.01f,
                   file: "收藏落点-150%DPI底条");
    }

    // ---- 原子写盘 + 杀软/句柄瞬态占用重试（2026-12-04）----

    [UnitTest]
    internal static void AtomicWrite_ReplacesCleanly_AndRecoversFromTransientLock()
    {
        string dir = Path.Combine(SelfTestTemp.Root, "inkteach-atomic-ut-" + Guid.NewGuid().ToString("N")[..8]);
        string path = Path.Combine(dir, "settings.json");
        try
        {
            // ① 新建与覆写：内容准确且目录里不留 .tmp 残渣。
            BackgroundSaver.WriteTextAtomic(path, "v1");
            Check.Equal("v1", File.ReadAllText(path), file: "原子写-新建");
            BackgroundSaver.WriteTextAtomic(path, "v2-updated");
            Check.Equal("v2-updated", File.ReadAllText(path), file: "原子写-覆写");
            Check.Equal(0, Directory.GetFiles(dir, "*.tmp").Length, file: "原子写-无临时残渣");

            // ② 模拟杀软短暂独占目标文件（50ms 后释放）：重试窗口（30+80+150ms）必须自动写成功。
            var holder = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            _ = System.Threading.Tasks.Task.Run(() =>
            {
                System.Threading.Thread.Sleep(50);
                holder.Dispose();
            });
            BackgroundSaver.WriteTextAtomic(path, "v3-after-lock");
            Check.Equal("v3-after-lock", File.ReadAllText(path), file: "原子写-瞬态锁重试");
            Check.Equal(0, Directory.GetFiles(dir, "*.tmp").Length, file: "原子写-重试后无残渣");
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            catch { /* 有意忽略：清理临时测试目录失败不影响断言结果（ADR-005 D5） */ }
        }
    }

    // ---- 扇形包围盒：圆弧必须算进来（2026-12-13）----

    /// <summary>
    /// 用户报"画扇形拖动旋转时出残影"。根因候选：扇形的三个控制点只是圆心 + 两条半径，
    /// 180° 以上的圆弧会鼓到控制点外接的外面；`PaddedBoundsOf`（松手提交）和
    /// `PreviewInkBounds`（拖动预览 / 选中框 / 脏区）若只按点算，就会漏掉鼓出去的那一大块，
    /// 屏幕上留下一圈旧弧。
    /// </summary>
    [UnitTest]
    internal static void Sector_Bounds_IncludeArcBulge()
    {
        var s = new Stroke { Tool = Tool.Sector, Kind = StrokeKind.Sector, Width = 8f };
        s.SetSectorFromCenter(0f, 0f, 100f, 0f, 270f);
        var local = new Vector2[s.Points.Count];
        for (int i = 0; i < local.Length; i++)
            local[i] = new Vector2(s.Points[i].X, s.Points[i].Y);

        // 270°：真实形体覆盖 x[-100,100] / y[-100,100]；三个控制点只有 x[0,100] / y[-100,0]。
        var padded = Stroke.PaddedBoundsOf(local, Matrix3x2.Identity, 8f, StrokeKind.Sector);
        Check.True(padded.MinX < -90f, $"PaddedBounds 漏了圆弧左侧：MinX={padded.MinX:F1}");
        Check.True(padded.MaxY > 90f, $"PaddedBounds 漏了圆弧下侧：MaxY={padded.MaxY:F1}");
        Check.True(padded.MaxX > 95f, $"PaddedBounds 右侧也不对：MaxX={padded.MaxX:F1}");

        var preview = s.PreviewInkBounds(local, Matrix3x2.Identity);
        Check.True(preview.MinX < -90f && preview.MaxY > 90f,
                   $"PreviewInkBounds 漏了圆弧：{preview.MinX:F1}..{preview.MaxX:F1} × {preview.MinY:F1}..{preview.MaxY:F1}");

        // 拖动预览的框和静止态的框必须同一口径，否则松手会跳一下。
        var world = s.WorldInkBounds;
        Check.Near(world.MinX, preview.MinX, 1f, file: "扇形包围盒-MinX");
        Check.Near(world.MaxX, preview.MaxX, 1f, file: "扇形包围盒-MaxX");
        Check.Near(world.MinY, preview.MinY, 1f, file: "扇形包围盒-MinY");
        Check.Near(world.MaxY, preview.MaxY, 1f, file: "扇形包围盒-MaxY");
    }

    // ---- 设置落盘：排期 + 失败可见（2026-12-16）----

    [UnitTest]
    internal static void SettingsSaveGate_Schedule_Coalesces_AndFailureThrottlesToast()
    {
        var g = new SettingsSaveGate();
        g.Schedule(1000);
        Check.True(!g.IsDue(1149), "未到期不应写盘");
        g.Schedule(1100); // 合成的到期点仍应是更早的 1150
        Check.True(g.IsDue(1150), "第一次排期到点应写");
        Check.True(g.OnFailed(1150, "磁盘已满"), "首次失败应提示");
        Check.True(g.FailureCount == 1 && g.LastError == "磁盘已满" && g.IsDue(2150),
            "失败应保留 1s 后重试并记原因");
        g.Schedule(1200);
        Check.True(g.WaitMs(1200) == 950 && !g.IsDue(2149), "失败后的编辑不应打破重试退避");
        Check.True(!g.OnFailed(1650, "磁盘已满"), "5 秒内同一错误不重复弹 toast");
        g.OnSaved();
        Check.True(g.SaveCount == 1 && g.LastError == "" && double.IsPositiveInfinity(g.DueMs),
            "成功后清脏/清到期");
    }

    [UnitTest]
    internal static void Settings_TrySave_FailureReturnsReason_SuccessRoundTrip()
    {
        string old = InkSettings.PathOverride;
        string dir = Path.Combine(SelfTestTemp.Root, "inkteach-settings-ut-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            Directory.CreateDirectory(dir);
            // 目标路径是目录 → 原子换名失败，TrySave 必须返回 false + 原因。
            string blocked = Path.Combine(dir, "blocked-settings");
            Directory.CreateDirectory(blocked);
            InkSettings.PathOverride = blocked;
            bool ok = InkSettings.TrySave(KeyMap.Default(), null, null, out string err);
            Check.True(!ok && !string.IsNullOrEmpty(err), $"失败应返回 false + 原因，实得 ok={ok} err={err}");

            InkSettings.PathOverride = Path.Combine(dir, "settings.json");
            var prefs = new System.Collections.Generic.Dictionary<string, string> { ["pageEdge"] = "0" };
            bool ok2 = InkSettings.TrySave(KeyMap.Default(), prefs, null, out err);
            Check.True(ok2 && File.Exists(InkSettings.PathOverride), $"正常写盘失败：{err}");
            string text = File.ReadAllText(InkSettings.PathOverride);
            Check.True(text.Contains("\"pageEdge\": \"0\""), "写出的 settings.json 缺 ui.pageEdge");
        }
        finally
        {
            InkSettings.PathOverride = old;
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            catch { /* 有意忽略：清理临时测试目录失败不影响断言结果（ADR-005 D5） */ }
        }
    }

    [UnitTest]
    internal static void UserDataPaths_NonSystemDrive_AndConfigurationMigration()
    {
        Check.True(UserDataPaths.ShouldUsePortableDirectory(@"D:\", @"C:\"));
        Check.True(!UserDataPaths.ShouldUsePortableDirectory(@"c:\", @"C:\"));
        Check.True(!UserDataPaths.ShouldUsePortableDirectory(null, @"C:\"));

        string root = Path.Combine(SelfTestTemp.Root, "inkteach-userdata-ut-" + Guid.NewGuid().ToString("N"));
        string legacy = Path.Combine(root, "legacy");
        string portable = Path.Combine(root, "InkTeach-data");
        try
        {
            Directory.CreateDirectory(Path.Combine(legacy, "profiles"));
            Directory.CreateDirectory(Path.Combine(portable, "profiles"));
            File.WriteAllText(Path.Combine(legacy, "settings.json"), "original-settings");
            File.WriteAllText(Path.Combine(legacy, "profiles", "active.txt"), "teacher");
            File.WriteAllText(Path.Combine(legacy, "profiles", "teacher.inkprofile.json"), "original-profile");
            File.WriteAllText(Path.Combine(portable, "profiles", "teacher.inkprofile.json"), "newer-profile");

            UserDataPaths.CopyInitialConfiguration(legacy, portable);
            Check.Equal("original-settings", File.ReadAllText(Path.Combine(portable, "settings.json")));
            Check.Equal("teacher", File.ReadAllText(Path.Combine(portable, "profiles", "active.txt")));
            Check.Equal("newer-profile", File.ReadAllText(Path.Combine(portable, "profiles", "teacher.inkprofile.json")));
            Check.Equal("original-settings", File.ReadAllText(Path.Combine(legacy, "settings.json")));

            File.Delete(Path.Combine(portable, "settings.json"));
            UserDataPaths.CopyInitialConfiguration(legacy, portable);
            Check.True(!File.Exists(Path.Combine(portable, "settings.json")), "用户清除配置后不能从旧盘恢复它");
        }
        finally
        {
            try { if (Directory.Exists(root)) Directory.Delete(root, true); }
            catch { /* 只清理本次测试专用目录。 */ }
        }
    }

    [UnitTest]
    internal static void AreaEraser_AllStrokeKinds_ProtectionAndMeltAudit()
        => AreaEraserAuditSupport.AuditAllKinds();

    [UnitTest]
    internal static void AreaEraser_CoordinateOutlineBreak_And_SectorExactSampling()
        => AreaEraserAuditSupport.AuditCoordinateAndSector();
}
