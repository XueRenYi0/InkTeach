// [职责] AI 题卡/作图展示工具（开发期）。
// [测试] --aishow

using System.Buffers;
using System.Diagnostics;
using System.Numerics;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Threading;
using Vortice.Direct2D1;
using Vortice.Mathematics;
using InkEngine;

namespace InkTeach;


internal sealed partial class App
{
    /// <summary>开发/自检期便捷方法：向画布插入一张示例 AI 题卡（供旧题卡交互自检使用）。</summary>
    private void InsertSampleAiCardForTest(string prompt = "给初二出三道二次函数题，中等难度，带答案")
    {
        if (TextBoxEditing) EndTextBoxEditFromUi(true);
        float u = MathF.Max(0.75f, DpiScale);
        var card = new TextBoxData
        {
            Role = TextBoxRole.AiQuestion,
            Unit = u,
            Title = "二次函数 · 3 道 · 中等",
            Meta = prompt,
            Paper = true,
            ReadOnly = true,
            Fill = new Color4(1f, 1f, 1f, 0.96f),
            Border = new Color4(0.84f, 0.87f, 0.92f, 1f),
        };
        card.Questions.Add(new TextBoxQuestion
        {
            Stem = "1. 已知二次函数 $y = x^2 - 4x + 3$，求其顶点坐标和对称轴。",
            Answer = "顶点 $(2, -1)$，对称轴 $x = 2$",
            Analysis = "配方得 $y = (x - 2)^2 - 1$。",
        });
        card.Questions.Add(new TextBoxQuestion
        {
            Stem = "2. 若抛物线 $y = ax^2 + 2x + 1$ 与 $x$ 轴只有一个交点，求 $a$ 的值。",
            Answer = "$a = 1$",
            Analysis = "由 $\\Delta = 4 - 4a = 0$ 得 $a = 1$。",
        });
        card.Questions.Add(new TextBoxQuestion
        {
            Stem = "3. 将 $y = x^2$ 向右平移 2 个单位、向上平移 1 个单位，写出解析式。",
            Answer = "$y = (x - 2)^2 + 1$",
            Analysis = "遵循左加右减、上加下减法则。",
        });
        float screenW = MathF.Max(800f, _virtualW);
        float maxW = MathF.Max(240f * u, MathF.Min(screenW * 0.8f, screenW - 32f * u));
        float minW = MathF.Min(360f * u, maxW);
        card.SetWidth(Math.Clamp(560f * u, minW, maxW));
        _ = card.EnsureLayout();

        float x = _virtualX + (screenW - card.Width) * 0.5f;
        float y = _virtualY - ViewOffsetY + MathF.Max(24f * u, (_virtualH - card.LayoutHeight) * 0.5f);

        var s = new Stroke
        {
            Tool = Tool.Marquee,
            Kind = StrokeKind.TextBox,
            TextBox = card,
            Color = new Color4(0.12f, 0.14f, 0.18f, 1f),
            Width = 0f,
        };
        s.SetPoints(new[]
        {
            new Vector2(x, y),
            new Vector2(x + card.Width, y + card.LayoutHeight),
        });
        Doc.AddStroke(s);
    }

    private void AiTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== AI 题卡自检（插入 / 折叠 / 存档 / 删除 / 撤销）===");
        BoardOn = true;
        Doc.Clear();
        Doc.ClearHistory();
        ViewOffsetY = 0f;

        int fails = 0;
        void Check(bool ok, string what)
        {
            Console.WriteLine((ok ? "  PASS  " : "  FAIL  ") + what);
            if (!ok) fails++;
        }

        InsertSampleAiCardForTest();
        Stroke card = null;
        foreach (var s in Doc.Strokes)
            if (s.Kind == StrokeKind.TextBox) { card = s; break; }

        Check(card != null, "插入一张题卡");
        Check(card?.TextBox != null && card.TextBox.Questions.Count == 3, "题卡有 3 道题");
        Check(card != null && !card.TextBox.ShowAnswers, "答案默认折叠");
        float h0 = card?.TextBox.LayoutHeight ?? 0f;
        Check(h0 > 100f, $"折叠高度 > 100（{h0:0}）");

        // ---- 拖动 / 改宽 / 点答案（走和真机同一条指针路径）----
        {
            var b = card.PaddedBounds;
            float sx = (b.MinX + b.MaxX) * 0.5f;
            float sy = b.MinY + 18f;
            TextBoxPointerDown(sx, sy);
            TextBoxPointerUp();
            Check(Doc.Selected.Count == 1 && ReferenceEquals(Doc.Selected[0], card),
                  "点卡片 = 选中（移动交给标准选中框）");

            float w0 = card.TextBox.Width;
            b = card.PaddedBounds;
            BeginTextBoxResize(card, SelHandle.Right, b.MaxX - 4f, b.MinY + 80f);
            UpdateSelectionGestureForTest(b.MaxX - 104f, b.MinY + 80f);
            EndSelectionGestureForTest();
            Check(card.TextBox.Width < w0 - 50f,
                  $"拖右边缘改宽（{w0:0} → {card.TextBox.Width:0}）");

            b = card.PaddedBounds;
            TextBoxLine firstToggle = null;
            foreach (var l in card.TextBox.EnsureLayout())
                if (l.Kind == TextBoxLineKind.Toggle) { firstToggle = l; break; }
            Check(firstToggle != null, "折叠态有「显示答案」按钮");
            if (firstToggle != null)
            {
                var local = new Vector2(card.Points[0].X + (firstToggle.Box.MinX + firstToggle.Box.MaxX) * 0.5f,
                                        card.Points[0].Y + (firstToggle.Box.MinY + firstToggle.Box.MaxY) * 0.5f);
                var canvas = Vector2.Transform(local, card.Transform);
                TextBoxPointerDown(canvas.X, canvas.Y + ViewOffsetY);
                TextBoxPointerUp();
                Check(card.TextBox.ShowAnswers, "点「显示答案」展开");
                TextBoxLine collapse = null;
                foreach (var l in card.TextBox.EnsureLayout())
                    if (l.Kind == TextBoxLineKind.Toggle) { collapse = l; break; }
                Check(collapse != null, "展开态有「收起答案」按钮");
                if (collapse != null)
                {
                    local = new Vector2(card.Points[0].X + (collapse.Box.MinX + collapse.Box.MaxX) * 0.5f,
                                        card.Points[0].Y + (collapse.Box.MinY + collapse.Box.MaxY) * 0.5f);
                    canvas = Vector2.Transform(local, card.Transform);
                    TextBoxPointerDown(canvas.X, canvas.Y + ViewOffsetY);
                    TextBoxPointerUp();
                    Check(!card.TextBox.ShowAnswers, "点「收起答案」折叠");
                }
            }
        }

        ToggleTextBoxAnswersForTest();
        Check(card != null && card.TextBox.ShowAnswers, "展开后 ShowAnswers = true");
        Check(card != null && card.TextBox.LayoutHeight > h0 + 50f,
              $"展开后变高（{h0:0} → {card?.TextBox.LayoutHeight:0}）");

        byte[] data = InkSerializer.Save(Doc);
        var loaded = InkSerializer.LoadStrokes(data, out _);
        Stroke lc = null;
        foreach (var s in loaded)
            if (s.Kind == StrokeKind.TextBox) { lc = s; break; }
        Check(lc != null, "存档能读回题卡");
        Check(lc?.TextBox != null && lc.TextBox.Questions.Count == 3, "读回 3 道题");
        Check(lc?.TextBox != null && lc.TextBox.ShowAnswers, "读回折叠状态");
        Check(lc?.TextBox != null && lc.TextBox.Title == card?.TextBox.Title, "读回标题");
        Check(lc != null && MathF.Abs((lc.PaddedBounds.MaxY - lc.PaddedBounds.MinY)
                                   - (card.PaddedBounds.MaxY - card.PaddedBounds.MinY)) < 2f,
              "读回后的卡片高度一致");

        Doc.RemoveStrokeWithUndo(card);
        bool gone = true;
        foreach (var s in Doc.Strokes)
            if (ReferenceEquals(s, card)) gone = false;
        Check(gone, "✕ 删除整卡");
        Doc.Undo();
        bool back = false;
        foreach (var s in Doc.Strokes)
            if (ReferenceEquals(s, card)) back = true;
        Check(back, "撤销恢复整卡");

        // ---- 普通文本框：同一套对象/存档/8 手柄 ----
        {
            Doc.Clear();
            Doc.ClearHistory();
            InsertPlainTextBoxForTest("普通文本框\n第二行中文");
            Stroke pt = Doc.Strokes.Count > 0 ? Doc.Strokes[^1] : null;
            Check(pt != null && pt.Kind == StrokeKind.TextBox
                  && pt.TextBox.Role == TextBoxRole.Normal
                  && pt.TextBox.Text.Contains("第二行"),
                  "普通文本框：Role=Normal、文字在");
            byte[] pd = InkSerializer.Save(Doc);
            var pl = InkSerializer.LoadStrokes(pd, out _);
            Stroke pt2 = null;
            foreach (var s in pl) if (s.Kind == StrokeKind.TextBox) { pt2 = s; break; }
            Check(pt2?.TextBox != null && pt2.TextBox.Role == TextBoxRole.Normal
                  && pt2.TextBox.Text.Contains("第二行"),
                  "普通文本框：存档读回文字与角色");

            var mathBox = TextBoxData.CreatePlain("整行公式：\n$$\\frac{\\sqrt{2}}{3}$$", 2f, 840f, 240f);
            var mathLines = mathBox.EnsureLayout();
            bool hasMath = false;
            foreach (var l in mathLines)
                if (l.Kind == TextBoxLineKind.Math && l.MathImage != null) { hasMath = true; break; }
            Check(!hasMath && mathBox.Text.Contains("$$\\frac{\\sqrt{2}}{3}$$"),
                  "普通文本框：整行 $$...$$ 按字面显示");

            var inlineBox = TextBoxData.CreatePlain("当 $x=1$ 时，$y=x^2$。", 2f, 840f, 240f);
            var inlineLines = inlineBox.EnsureLayout();
            bool hasInlineMath = false;
            foreach (var l in inlineLines)
                if (l.Runs != null)
                    foreach (var r in l.Runs)
                        if (r.IsMath) { hasInlineMath = true; break; }
            Check(!hasInlineMath && inlineBox.Text.Contains("$x=1$"),
                  "普通文本框：行内 $...$ 按字面显示");

            // 8 手柄：右下角拖拽 = 同时改宽高，字号不变
            if (pt != null)
            {
                Doc.SelectOnly(new[] { pt });
                var frame = SelectionHandles.FrameOf(Doc.Selected);
                var br = SelectionHandles.CanvasPosition(SelHandle.BottomRight, frame, UiUnit);
                float w0 = pt.TextBox.Width, ph0 = pt.TextBox.Height;
                SelectionGestureForTest(br.X, br.Y);
                UpdateSelectionGestureForTest(br.X + 80f, br.Y + 60f);
                EndSelectionGestureForTest();
                Check(pt.TextBox.Width > w0 + 50f && pt.TextBox.Height > ph0 + 30f,
                      $"8 手柄右下角：改宽高（{w0:0}×{ph0:0} → {pt.TextBox.Width:0}×{pt.TextBox.Height:0}）");

                Doc.Undo();
                Check(MathF.Abs(pt.TextBox.Width - w0) < 2f && MathF.Abs(pt.TextBox.Height - ph0) < 2f,
                      $"改宽高可撤销（回到 {w0:0}×{ph0:0}）");
                Doc.Redo();

                float fs0 = pt.TextBox.FontSize;
                pt.TextBox.FontSize = MathF.Min(72f, fs0 + 4f);
                pt.TextBox.InvalidateLayout();
                Check(pt.TextBox.FontSize > fs0, $"文本框字号可改：{fs0:0} → {pt.TextBox.FontSize:0}");
            }
        }

        Console.WriteLine(fails == 0 ? "AI 题卡自检：全部通过" : $"AI 题卡自检：{fails} 项失败");
        ExitCode = fails == 0 ? 0 : 1;
        _quit = true;
    }

    /// <summary>自检用：画一个简单的立体几何线框（正方体）当题目配图。</summary>
    /// <summary>P1 图片块自检：AI 题卡题干后配图、OCR 卡底部配图、存读。</summary>
    private void FigureTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== 题目图片块：AI 题卡 / OCR 卡 ===");
        SetUiFactory(() => new InkUi.FullUi());
        PassThrough = false;
        BoardOn = true;
        SetBoardFromUi(true);
        Tool = Tool.Marquee;
        ShowHud = false;
        float u = MathF.Max(0.75f, DpiScale);
        var figure = FigureRenderer.Render(FigureRenderer.SampleTriangle());

        Doc.Clear();
        Doc.ClearHistory();
        InsertSampleAiCardForTest();
        Stroke card = null;
        foreach (var s in Doc.Strokes)
            if (s.Kind == StrokeKind.TextBox) { card = s; break; }
        if (card?.TextBox != null)
        {
            var b = card.TextBox;
            b.Title = "平面几何 · 中等 · 1 道";
            b.Meta = "自检示例 · 结构化题图";
            while (b.Questions.Count > 1) b.Questions.RemoveAt(b.Questions.Count - 1);
            b.Questions[0].Stem = "如图，在直角三角形 ABC 中，∠A=90°，AB=4，AC=3，求斜边 BC 的长。";
            b.Questions[0].Answer = "BC = 5";
            b.Questions[0].Analysis = "由勾股定理：BC² = AB² + AC² = 4² + 3² = 25，所以 BC = 5。";
            b.Questions[0].Figure = figure;
            b.Width = 680f * u;
            b.AutoWidth = false;
            b.InvalidateLayout();
            _ = b.EnsureLayout();
            float x = _virtualX + _virtualW * 0.5f - b.Width * 0.5f;
            float y = MathF.Max(_virtualY - ViewOffsetY + 16f * u,
                                (_virtualY + _virtualH) * 0.5f - ViewOffsetY - b.Height * 0.5f);
            card.SetTextBoxRect(new Vector2(x, y), b.Width, b.Height);
            card.SyncTextBoxBounds();
            Doc.RefreshStrokeGrid(card);
        }
        Doc.SelectOnly(Array.Empty<Stroke>());
        SettleFrames(300);
        ScreenProbe.SaveBmp("reports/figure-ai-card.bmp",
            (int)_virtualX, (int)_virtualY, (int)_virtualW, (int)_virtualH);
        bool hasImage = false;
        if (card?.TextBox != null)
            foreach (var l in card.TextBox.EnsureLayout())
                if (l.Kind == TextBoxLineKind.Image && l.Image != null) { hasImage = true; break; }
        Console.WriteLine($"AI 题卡图片块：figure={card?.TextBox?.Questions[0].Figure != null} layoutImage={hasImage}");

        var bytes = InkSerializer.Save(Doc);
        InkSerializer.LoadInto(Doc, bytes);
        Stroke loaded = null;
        foreach (var s in Doc.Strokes)
            if (s.Kind == StrokeKind.TextBox) { loaded = s; break; }
        bool kept = loaded?.TextBox?.Questions.Count > 0
                    && loaded.TextBox.Questions[0].Figure != null;
        Console.WriteLine($"AI 题卡图片存读：{kept}");

        // OCR 结果卡：整体图放在识别文字底部。
        Doc.Clear();
        Doc.ClearHistory();
        InsertPlainTextBoxForTest("OCR 识别结果：\n已知正方体 ABCD-A1B1C1D1，AB=2，求体对角线长度。");
        Stroke ocr = Doc.Strokes.Count > 0 ? Doc.Strokes[^1] : null;
        if (ocr?.TextBox != null)
        {
            var b = ocr.TextBox;
            b.Rich = true;
            b.ReadOnly = true;
            b.Paper = true;
            b.Fill = TextBoxBackground.Fill(1, BoardColor, card: true);
            b.Border = TextBoxBackground.Border(1, BoardColor, card: true);
            b.Figure = figure;
            b.AutoWidth = false;
            b.Width = 680f * u;
            b.FontSize = 15f;
            b.InvalidateLayout();
            b.FitToContent(b.Width, 0f, fitWidth: false);
            float x = _virtualX + _virtualW * 0.5f - b.Width * 0.5f;
            float y = MathF.Max(_virtualY - ViewOffsetY + 16f * u,
                                (_virtualY + _virtualH) * 0.5f - ViewOffsetY - b.Height * 0.5f);
            ocr.SetTextBoxRect(new Vector2(x, y), b.Width, b.Height);
            ocr.SyncTextBoxBounds();
            Doc.RefreshStrokeGrid(ocr);
        }
        Doc.SelectOnly(Array.Empty<Stroke>());
        SettleFrames(300);
        ScreenProbe.SaveBmp("reports/figure-ocr-card.bmp",
            (int)_virtualX, (int)_virtualY, (int)_virtualW, (int)_virtualH);
        Console.WriteLine("出图：reports/figure-ai-card.bmp / figure-ocr-card.bmp");
    }

    /// <summary>AI 作图 v2：经 AiPlotMapper 直接生成 v11.3 原生数学对象并出图。</summary>
    private void AiPlotTest()
    {
        Console.WriteLine();
        Console.WriteLine("=== AI 作图 v2（原生 CustomFunc / 圆锥 / Solid2 / PlaneGeom2）===");
        SetUiFactory(() => new InkUi.FullUi());
        PassThrough = false;
        BoardOn = true;
        SetBoardFromUi(true);
        Tool = Tool.Marquee;
        ShowHud = false;
        var box = new RectF
        {
            MinX = _virtualX + _virtualW * 0.14f,
            MinY = _virtualY + _virtualH * 0.16f,
            MaxX = _virtualX + _virtualW * 0.86f,
            MaxY = _virtualY + _virtualH * 0.84f,
        };
        var ink = new Color4(0.12f, 0.14f, 0.18f, 1f);

        void ShowCase(string name, PlotSpec spec)
        {
            Doc.Clear();
            Doc.ClearHistory();
            var strokes = AiPlotMapper.BuildStrokes(spec, box, DpiScale, ink);
            foreach (var st in strokes) Doc.AddStroke(st);
            if (strokes.Count > 0) Doc.SelectOnly(strokes);
            SettleFrames(300);
            string shot = $"reports/shots/stage2-aiplot-{name}.bmp";
            Directory.CreateDirectory("reports/shots");
            ScreenProbe.SaveBmp(shot, (int)_virtualX, (int)_virtualY, (int)_virtualW, (int)_virtualH);
            Console.WriteLine($"  [{name}] strokes={strokes.Count} first={(strokes.Count > 0 ? strokes[0].Kind.ToString() : "none")} -> {shot}");
        }

        var fnSpec = new PlotSpec { Kind = "functions", XMin = -4f, XMax = 4f, Title = "含参二次函数" };
        fnSpec.Params["a"] = 1.0;
        fnSpec.Series.Add(new PlotSeries { Expr = "a*x^2 - 2*x + 1" });
        ShowCase("func", fnSpec);

        var solidSpec = new PlotSpec { Kind = "solid", SolidType = "cube", Title = "正方体" };
        ShowCase("solid", solidSpec);

        var triSpec = new PlotSpec { Kind = "plane", PlaneType = "triangle", Figure = new FigureSpec() };
        triSpec.Figure.Points2D["A"] = new Vector2(0, 0);
        triSpec.Figure.Points2D["B"] = new Vector2(4, 0);
        triSpec.Figure.Points2D["C"] = new Vector2(0, 3);
        ShowCase("plane", triSpec);
    }
}
