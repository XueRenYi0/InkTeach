// [职责] AI 手写优化：选中文字 → 识别 → 字形重排。
// [测试] --handreplace

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Vortice.Mathematics;

namespace InkEngine;

/// <summary>
/// AI 菜单的识别运行时：
///   选中文字笔迹 → 渲染成白底 PNG → 调 <see cref="OcrClient"/> → 逐行 Recognize
///   → 回到主线程放进文本框 / 继续识别作图（一步撤销）。
///
/// 网络在后台线程跑，主循环只做“取结果 + 改文档”，界面不会卡。
/// </summary>
public partial class InkEngine
{
    private enum HandOcrMode { TextBox, Plot }

    private sealed class HandOcrDone
    {
        public List<Stroke> Selected;
        public RectF Region;
        public OcrClient.OcrResult Result;
        public HandOcrMode Mode;
        public Color4 InkColor;
    }

    private bool _handOcrBusy;
    private string _handOcrStatus = "";
    private HandOcrDone _handOcrDone;
    private CancellationTokenSource _handOcrCts;
    private int _handOcrGeneration;

    internal bool HandOcrBusy => _handOcrBusy;
    internal string HandOcrStatus => _handOcrStatus;

    private void SetHandOcrStatus(string text)
    {
        _handOcrStatus = text ?? "";
        NotifyUiStateChanged();
        InvalidateUi();
    }

    /// <summary>AI 菜单「识别到文本框」：识别后放进普通文本框（公式用 $...$ 渲染）。</summary>
    internal void RecognizeToTextBoxFromUi()
        => StartHandOcr(HandOcrMode.TextBox);

    /// <summary>
    /// AI 菜单「识别成题卡」：选中图片 → OCR → 一题一条 → 一张卡（原图保留）。
    /// 图片只给这一个识别入口：手写那边已经有「识别文本」，再来一个用户分不清。
    /// </summary>
    internal void RecognizeImageCardFromUi()
    {
        Stroke image = null;
        int images = 0;
        foreach (var s in Doc.Selected)
        {
            if (s == null || s.Kind != StrokeKind.Image || s.Image == null) continue;
            images++;
            if (image == null) image = s;
        }
        if (image == null)
        {
            SetHandOcrStatus("请先选中一张图片");
            return;
        }
        if (images > 1)
            SetHandOcrStatus($"一次识别一张：先处理选中的第一张（共 {images} 张）");
        else
            SetHandOcrStatus("正在识别图片里的内容…");
        InsertImageCardFromUi(image, autoContent: true);
    }

    /// <summary>
    /// AI 菜单「识别作图」：
    ///   · 选中图片 → 模型直接看图，反推函数/圆锥/几何；
    ///   · 选中文本框/题卡 → 用现有文字直接解析；
    ///   · 选中手写 → OCR 成文字后走同一套作图解析。
    /// </summary>
    internal void RecognizePlotFromUi()
    {
        if (Doc.Selected.Count == 1)
        {
            var only = Doc.Selected[0];
            if (only.Kind == StrokeKind.Image && only.Image != null)
            {
                InsertAiPlotFromImageFromUi(only);
                return;
            }
            if (only.Kind == StrokeKind.Figure)
            {
                SetHandOcrStatus("已经是矢量图：选中后拖参数滑杆即可");
                return;
            }
            if (only.Kind == StrokeKind.TextBox && only.TextBox != null)
            {
                string text = PlotPromptFromTextBox(only.TextBox);
                if (text.Length > 0)
                {
                    SetHandOcrStatus("已读取题目，正在解析作图…");
                    InsertAiPlotFromUi(text);
                }
                else SetHandOcrStatus("文本框里没有可作图的题目");
                return;
            }
        }

        // 手写选区：直接把笔迹渲染成 PNG 让模型看图，不再先 OCR 再解析。
        // 这样大括号/分段/上下标不会在“OCR → 文本 → 再解析”两步里丢一次。
        var ink = new List<Stroke>();
        foreach (var s in Doc.Selected)
        {
            if (s == null || s.Kind != StrokeKind.Freehand || s.Tool == Tool.Highlighter
                || s.Locked || s.IsImage || s.IsShape) continue;
            ink.Add(s);
        }
        if (ink.Count > 0)
        {
            var region = EditRegion.Of(ink);
            byte[] png = region.IsEmpty ? null : RenderSelectionPng(ink, region);
            if (png != null)
            {
                SetHandOcrStatus("正在看图作图中…");
                InsertAiPlotFromPngFromUi(
                    png, "这是一道手写数学题/函数题，请只根据题目作图，不需要求交点。");
                return;
            }
        }

        StartHandOcr(HandOcrMode.Plot);
    }

    /// <summary>文本框/题卡 → 作图提示词（普通文本 + 所有题干）。</summary>
    internal static string PlotPromptFromTextBox(TextBoxData b)
    {
        if (b == null) return "";
        var sb = new System.Text.StringBuilder();
        if (!string.IsNullOrWhiteSpace(b.Text)) sb.AppendLine(b.Text);
        foreach (var q in b.Questions)
            if (!string.IsNullOrWhiteSpace(q.Stem)) sb.AppendLine(q.Stem);
        return sb.ToString().Trim();
    }

    private void StartHandOcr(HandOcrMode mode)
    {
        if (_handOcrBusy)
        {
            SetHandOcrStatus("正在识别，请稍候…");
            return;
        }

        var selected = new List<Stroke>();
        foreach (var s in Doc.Selected)
        {
            if (s == null) continue;
            if (s.Kind != StrokeKind.Freehand) continue;
            if (s.Tool == Tool.Highlighter) continue;
            if (s.Locked || s.IsImage || s.IsShape) continue;
            selected.Add(s);
        }
        if (selected.Count == 0)
        {
            SetHandOcrStatus(mode == HandOcrMode.Plot
                ? "请选中题目文字/手写题，或单张题目图片"
                : "先框选要识别的文字笔迹");
            return;
        }

        // 「识别作图」只需要题目文字：把图形长线从 OCR 图里剔掉（公式分式线一般 <350）。
        if (mode == HandOcrMode.Plot)
        {
            var textOnly = new List<Stroke>();
            foreach (var s in selected)
            {
                var b = s.WorldInkBounds;
                if (b.IsEmpty) continue;
                if (b.MaxX - b.MinX <= 360f && b.MaxY - b.MinY <= 190f) textOnly.Add(s);
            }
            if (textOnly.Count >= 3) selected = textOnly;
        }

        var cfg = OcrClient.LoadConfig();
        if (!cfg.IsConfigured)
        {
            SetHandOcrStatus("未配置识别服务（ai.json）");
            return;
        }

        string font = GlyphText.HandwritingFontPath;
        if (mode != HandOcrMode.Plot && string.IsNullOrEmpty(font))
        {
            SetHandOcrStatus("系统缺少可用字体");
            return;
        }

        var region = EditRegion.Of(selected);
        if (region.IsEmpty)
        {
            SetHandOcrStatus("选区没有墨迹");
            return;
        }

        var inkColor = DominantInkColor(selected);

        byte[] png = RenderSelectionPng(selected, region);
        if (png == null)
        {
            SetHandOcrStatus("选区太大，请只框选一块文字");
            return;
        }

        _handOcrBusy = true;
        SetHandOcrStatus(mode == HandOcrMode.TextBox
            ? "识别中…（文本框）"
            : "识别作图中…（先认题，再解析）");

        _handOcrCts?.Cancel();
        _handOcrCts = new CancellationTokenSource();
        int gen = ++_handOcrGeneration;
        var ct = _handOcrCts.Token;

        Task.Run(async () =>
        {
            string prompt = mode == HandOcrMode.TextBox
                ? OcrClient.BoxPrompt
                : OcrClient.BoardPrompt;
            var result = await OcrClient.RecognizeAsync(png, cfg, prompt, ct,
                                        withBoxes: mode == HandOcrMode.TextBox)
                                        .ConfigureAwait(false);
            if (gen != Volatile.Read(ref _handOcrGeneration)) return;
            var done = new HandOcrDone { Selected = selected, Region = region, Result = result,
                                          Mode = mode, InkColor = inkColor };
            Interlocked.Exchange(ref _handOcrDone, done);
        });
    }

    /// <summary>主循环每帧调一次：把后台识别结果搬回文档（只在主线程改 Doc）。</summary>
    internal void StepHandwritingOcr()
    {
        var done = Interlocked.Exchange(ref _handOcrDone, null);
        if (done == null) return;

        _handOcrBusy = false;
        if (done.Result == null)
        {
            SetHandOcrStatus("识别失败：没有返回结果");
            return;
        }
        if (!done.Result.Ok)
        {
            string why = string.IsNullOrWhiteSpace(done.Result.Error) ? "未知错误" : done.Result.Error;
            Console.WriteLine($"[手写优化] 识别失败：{why}（{done.Result.Seconds:F1}s）");
            SetHandOcrStatus("识别失败：" + Clip(why, 26));
            return;
        }
        if (SelfCheckMode)
        {
            Console.WriteLine($"[手写优化] OCR 返回 {done.Result.Lines.Length} 行：");
            for (int i = 0; i < done.Result.Lines.Length; i++)
            {
                string t = done.Result.Lines[i];
                if (t.Length > 70) t = t[..70] + "…";
                Console.WriteLine($"  {i + 1,2}. math={OcrText.HasMath(t)}  {t}");
            }
        }

        // 识别期间选区可能被改掉 / 撤销；对象不在了就放弃，绝不误删。
        var alive = new HashSet<Stroke>(Doc.Strokes);
        foreach (var s in done.Selected)
            if (!alive.Contains(s))
            {
                SetHandOcrStatus("选区已变化，已取消");
                return;
            }

        if (done.Mode == HandOcrMode.Plot)
        {
            var plotLines = new List<string>();
            foreach (var line in done.Result.Lines)
                if (!IsEmptyOcrLine(line)) plotLines.Add(line);
            string text = string.Join("\n", plotLines);
            if (string.IsNullOrWhiteSpace(text))
            {
                SetHandOcrStatus("没认出题目文字，请只框选题目");
                return;
            }
            SetHandOcrStatus("已认出题目，正在解析作图…");
            Console.WriteLine($"[识别作图] OCR {done.Result.Lines.Length} 行，{done.Result.Seconds:F1}s");
            InsertAiPlotFromUi(text);
            return;
        }

        if (done.Mode == HandOcrMode.TextBox)
        {
            string text = string.Join("\n", done.Result.Lines);
            if (string.IsNullOrWhiteSpace(text))
            {
                SetHandOcrStatus("识别结果为空");
                return;
            }
            var boxes = CreateRecognizedTextBoxes(done);
            if (boxes.Count == 0)
            {
                SetHandOcrStatus("创建文本框失败");
                return;
            }
            // 识别成功：原墨迹删除 + 新文本框加入，**一步撤销**。
            // 之前只加框不删墨：98% 白纸底下会透出原笔迹（2026-11-09 实测“鬼影”）。
            var remove = new RemoveStrokesAction();
            var seen = new HashSet<Stroke>();
            foreach (var s in done.Selected)
            {
                if (!seen.Add(s)) continue;
                int idx = Doc.Strokes.IndexOf(s);
                if (idx >= 0) remove.Items.Add((idx, s));
            }
            var add = new AddStrokesAction();
            add.Strokes.AddRange(boxes);
            remove.Redo(Doc);
            add.Redo(Doc);
            Doc.CommitCompound(remove, add);
            // 2026-11-08 用户定：识别完**默认不选中**新文本框。
            // 选中会立刻弹出操作条 + 手柄，把刚识别出来的字盖住，编辑反而更别扭；
            // 不选中时它就是页面上的普通文字，单击选中、双击编辑。
            Doc.Selected.Clear();
            _dirty = true;
            ShowToast(boxes.Count > 1
                ? $"已识别为文本（{boxes.Count} 栏）· 双击编辑 · 可撤销"
                : "已识别为文本 · 双击编辑 · 可撤销");
            Console.WriteLine($"[识别到文本框] {done.Result.Lines.Length} 行，{done.Result.Seconds:F1}s，" +
                              $"{boxes.Count} 个文本框（默认不选中）");
            SetHandOcrStatus(boxes.Count > 1
                ? $"已识别 {done.Result.Lines.Length} 行 → {boxes.Count} 栏文本"
                : $"已识别 {done.Result.Lines.Length} 行 → 文本");
            return;
        }
    }

    /// <summary>
    /// 识别结果 → 普通文本框。尽量贴近原选区：
    ///   · 框宽 = 选区宽 + 左右内边距，位置从原选区左上角开始；
    ///   · 字号 / 行距由“贴近墨迹的几何行”反推；
    ///   · 每一行自己的墨色（红蓝批注分得开），公式也在对应行色里烘；
    ///   · 双栏板书按 OCR bbox 的 x 空隙拆成两个框，避免把两栏叠成一长条。
    /// </summary>
    private List<Stroke> CreateRecognizedTextBoxes(HandOcrDone done)
    {
        var items = done.Result.Items;
        if (items.Count == done.Result.Lines.Length && items.Count > 3)
        {
            var groups = SplitColumns(items);
            if (groups.Count > 1)
            {
                var multi = new List<Stroke>();
                foreach (var group in groups)
                {
                    var s = CreateRecognizedTextBoxForGroup(done, group);
                    if (s != null) multi.Add(s);
                }
                if (multi.Count > 0) return multi;
            }
        }

        var one = CreateRecognizedTextBoxForGroup(done,
            items.Count == done.Result.Lines.Length ? items : null);
        return one != null ? new List<Stroke> { one } : new List<Stroke>();
    }

    private Stroke CreateRecognizedTextBoxForGroup(HandOcrDone done, List<OcrClient.OcrLine> items)
    {
        bool useItems = items != null && items.Count > 0;
        var lines = new List<string>();
        if (useItems) foreach (var item in items) lines.Add(item.Text);
        else lines.AddRange(done.Result.Lines);
        lines.RemoveAll(IsEmptyOcrLine);
        string text = string.Join("\n", lines);
        if (string.IsNullOrWhiteSpace(text)) return null;

        var region = useItems ? ItemsRegion(items, done.Region) : done.Region;
        region = region.Inflate(10f);
        var pngBox = done.Region.Inflate(12f);
        float u = MathF.Max(0.75f, DpiScale);
        float pad = 18f * u;

        var colors = new List<Color4>();
        var heights = new List<float>();
        var centers = new List<float>();

        if (useItems)
        {
            foreach (var item in items)
            {
                if (item.HasBox)
                {
                    var box = ItemBox(item, pngBox);
                    colors.Add(DominantInkColor(done.Selected, box));
                    heights.Add(box.MaxY - box.MinY);
                    centers.Add((box.MinY + box.MaxY) * 0.5f);
                }
                else colors.Add(done.InkColor);
            }
        }
        else
        {
            for (int i = 0; i < lines.Count; i++) colors.Add(done.InkColor);
        }

        float medianH = LowerMedian(heights, 0.5f);
        if (medianH <= 0f)
            medianH = (region.MaxY - region.MinY) / MathF.Max(1f, lines.Count);

        centers.Sort();
        var gaps = new List<float>();
        for (int i = 1; i < centers.Count; i++)
        {
            float gap = centers[i] - centers[i - 1];
            if (gap > 1f) gaps.Add(gap);
        }
        float pitch = Median(gaps);

        // 两个估计取大：贴近墨迹的行高，和“行中心距 / 1.75”。
        bool enoughLines = heights.Count >= lines.Count;
        float fontPx = Math.Clamp(MathF.Max(medianH * 0.76f,
                                            pitch > 0f && enoughLines ? pitch / 1.75f : 0f),
                                  9f * u, 72f * u);

        float spacing = enoughLines && pitch > 0f
            ? Math.Clamp(pitch / fontPx, 1.0f, 2.2f)
            : TextBoxFaces.DefaultLineSpacing;

        float boxW = MathF.Max(120f * u, (region.MaxX - region.MinX) + pad * 2f);
        var target = new RectF
        {
            MinX = region.MinX - pad,
            MinY = region.MinY - pad,
            MaxX = region.MinX - pad + boxW,
            MaxY = region.MaxY + pad,
        };
        if (SelfCheckMode)
        {
            int boxes = 0;
            if (useItems) foreach (var item in items) if (item.HasBox) boxes++;
            Console.WriteLine($"[布局] 选区 {(region.MaxX - region.MinX):F0}×{(region.MaxY - region.MinY):F0}，" +
                              $"OCR {items?.Count ?? 0} 行（bbox {boxes}），行框 {heights.Count}，" +
                              $"中位行高 {medianH:F1} → 字号 {fontPx / u:F1}px，行距 {spacing:F2}×");
        }
        var card = CreatePlainTextBoxAt(text, target, done.InkColor, DefaultTextFace,
                                        spacing, fontPx / u, colors, addToDoc: false);
        if (card?.TextBox != null)
        {
            // OCR 结果是**只读富文本卡**：文字 + 公式混排，但不进文字编辑。
            card.TextBox.Rich = true;
            card.TextBox.ReadOnly = true;
            card.TextBox.FaceName = DefaultTextFaceName;   // 上次用过的字体
            card.TextBox.FitToContent(card.TextBox.Width, 0f, fitWidth: false);
            card.SyncTextBoxBounds();
        }
        return card;
    }

    private static RectF ItemBox(OcrClient.OcrLine item, RectF pngBox)
        => new()
        {
            MinX = pngBox.MinX + item.X0 * (pngBox.MaxX - pngBox.MinX),
            MinY = pngBox.MinY + item.Y0 * (pngBox.MaxY - pngBox.MinY),
            MaxX = pngBox.MinX + item.X1 * (pngBox.MaxX - pngBox.MinX),
            MaxY = pngBox.MinY + item.Y1 * (pngBox.MaxY - pngBox.MinY),
        };

    private static RectF ItemsRegion(List<OcrClient.OcrLine> items, RectF fallback)
    {
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        foreach (var item in items)
        {
            if (!item.HasBox) continue;
            x0 = MathF.Min(x0, item.X0);
            y0 = MathF.Min(y0, item.Y0);
            x1 = MathF.Max(x1, item.X1);
            y1 = MathF.Max(y1, item.Y1);
        }
        if (x1 <= x0 || y1 <= y0) return fallback;
        var pngBox = fallback.Inflate(12f);
        return new RectF
        {
            MinX = pngBox.MinX + x0 * (pngBox.MaxX - pngBox.MinX),
            MinY = pngBox.MinY + y0 * (pngBox.MaxY - pngBox.MinY),
            MaxX = pngBox.MinX + x1 * (pngBox.MaxX - pngBox.MinX),
            MaxY = pngBox.MinY + y1 * (pngBox.MaxY - pngBox.MinY),
        };
    }

    /// <summary>
    /// 按 OCR bbox 的 x0 最大空隙拆栏。只在“空隙 &gt; 0.2 图片宽、两边都有 4 行以上”时拆，
    /// 单栏板书（b1/b2）不会被误拆；双栏（b3）左右各成一块。
    /// </summary>
    private static List<List<OcrClient.OcrLine>> SplitColumns(List<OcrClient.OcrLine> items)
    {
        var groups = new List<List<OcrClient.OcrLine>>();
        SplitColumns(items, groups, 0);
        groups.Sort((a, b) => MinX(a).CompareTo(MinX(b)));
        return groups;

        static float MinX(List<OcrClient.OcrLine> list)
        {
            float m = float.MaxValue;
            foreach (var i in list) if (i.HasBox) m = MathF.Min(m, i.X0);
            return m;
        }
    }

    private static void SplitColumns(List<OcrClient.OcrLine> items,
                                     List<List<OcrClient.OcrLine>> groups, int depth)
    {
        if (depth >= 3 || items.Count < 8)
        {
            groups.Add(items);
            return;
        }

        var xs = new List<float>();
        foreach (var item in items) if (item.HasBox) xs.Add((item.X0 + item.X1) * 0.5f);
        if (xs.Count < items.Count * 0.75f)
        {
            groups.Add(items);
            return;
        }
        xs.Sort();

        float bestGap = 0f, cut = 0f;
        for (int i = 1; i < xs.Count; i++)
        {
            float gap = xs[i] - xs[i - 1];
            if (gap > bestGap) { bestGap = gap; cut = (xs[i] + xs[i - 1]) * 0.5f; }
        }
        if (bestGap < 0.2f)
        {
            groups.Add(items);
            return;
        }

        var left = new List<OcrClient.OcrLine>();
        var right = new List<OcrClient.OcrLine>();
        bool seenRight = false;
        foreach (var item in items)
        {
            float cx = (item.X0 + item.X1) * 0.5f;
            bool isRight = item.HasBox ? cx >= cut : seenRight;
            if (item.HasBox && cx >= cut) seenRight = true;
            (isRight ? right : left).Add(item);
        }
        if (left.Count < 4 || right.Count < 4)
        {
            groups.Add(items);
            return;
        }

        // 两栏的横向范围必须基本不重叠；交叠说明是“宽左栏 + 右侧批注”，
        // 硬拆会让两个纸面互相盖住（b3 实测），这种宁可保持一个长框。
        float leftMax = float.MinValue, rightMin = float.MaxValue;
        foreach (var item in left) if (item.HasBox) leftMax = MathF.Max(leftMax, item.X1);
        foreach (var item in right) if (item.HasBox) rightMin = MathF.Min(rightMin, item.X0);
        if (leftMax > rightMin + 0.08f)
        {
            groups.Add(items);
            return;
        }

        SplitColumns(left, groups, depth + 1);
        SplitColumns(right, groups, depth + 1);
    }

    /// <summary>选中笔迹在指定框内的主色（按框内点数分 红 / 蓝 / 其它三桶）。</summary>
    private static Color4 DominantInkColor(IReadOnlyList<Stroke> strokes, RectF area)
    {
        int rw = 0, bw = 0, ow = 0;
        float rr = 0, rg = 0, rb = 0, br = 0, bg = 0, bb = 0, or_ = 0, og = 0, ob = 0;
        foreach (var s in strokes)
        {
            int inside = 0;
            foreach (var p in s.Points)
                if (p.X >= area.MinX && p.X <= area.MaxX && p.Y >= area.MinY && p.Y <= area.MaxY)
                    inside++;
            if (inside == 0) continue;

            var c = s.Color;
            int w = inside;
            bool red = c.R > c.B * 1.25f && c.R > 0.35f;
            bool blue = c.B > c.R * 1.25f && c.B > 0.35f;
            if (red) { rw += w; rr += c.R * w; rg += c.G * w; rb += c.B * w; }
            else if (blue) { bw += w; br += c.R * w; bg += c.G * w; bb += c.B * w; }
            else { ow += w; or_ += c.R * w; og += c.G * w; ob += c.B * w; }
        }
        if (rw == 0 && bw == 0 && ow == 0) return new Color4(0.86f, 0.16f, 0.12f, 1f);
        if (rw >= bw && rw >= ow && rw > 0) return new Color4(rr / rw, rg / rw, rb / rw, 1f);
        if (bw >= rw && bw >= ow && bw > 0) return new Color4(br / bw, bg / bw, bb / bw, 1f);
        return new Color4(or_ / ow, og / ow, ob / ow, 1f);
    }

    private static float Median(List<float> values)
    {
        if (values == null || values.Count == 0) return 0f;
        var copy = new List<float>(values);
        copy.Sort();
        return copy[copy.Count / 2];
    }

    /// <summary>低位数：按比例取排序后的值，避免一行分式/上下标把字号估大。</summary>
    private static float LowerMedian(List<float> values, float percentile)
    {
        if (values == null || values.Count == 0) return 0f;
        var copy = new List<float>(values);
        copy.Sort();
        int i = (int)MathF.Round((copy.Count - 1) * Math.Clamp(percentile, 0f, 1f));
        return copy[Math.Clamp(i, 0, copy.Count - 1)];
    }

    /// <summary>选中笔迹的主色（按点数分 红 / 蓝 / 其它三桶，取占比最大的那桶）。</summary>
    private static Color4 DominantInkColor(IReadOnlyList<Stroke> strokes)
    {
        int rw = 0, bw = 0, ow = 0;
        float rr = 0, rg = 0, rb = 0, br = 0, bg = 0, bb = 0, or_ = 0, og = 0, ob = 0;
        foreach (var s in strokes)
        {
            var c = s.Color;
            int w = Math.Max(1, s.Points.Count);
            bool red = c.R > c.B * 1.25f && c.R > 0.35f;
            bool blue = c.B > c.R * 1.25f && c.B > 0.35f;
            if (red) { rw += w; rr += c.R * w; rg += c.G * w; rb += c.B * w; }
            else if (blue) { bw += w; br += c.R * w; bg += c.G * w; bb += c.B * w; }
            else { ow += w; or_ += c.R * w; og += c.G * w; ob += c.B * w; }
        }
        if (rw >= bw && rw >= ow && rw > 0) return new Color4(rr / rw, rg / rw, rb / rw, 1f);
        if (bw >= rw && bw >= ow && bw > 0) return new Color4(br / bw, bg / bw, bb / bw, 1f);
        if (ow > 0) return new Color4(or_ / ow, og / ow, ob / ow, 1f);
        return new Color4(0.86f, 0.16f, 0.12f, 1f);
    }

    /// <summary>把选中笔迹渲染成白底 PNG（OCR 接口只吃图片）。</summary>
    private byte[] RenderSelectionPng(IReadOnlyList<Stroke> selected, RectF region)
    {
        if (_windows.Count == 0) return null;
        var box = region.Inflate(12f);
        int w = Math.Max(1, (int)MathF.Ceiling(box.MaxX - box.MinX));
        int h = Math.Max(1, (int)MathF.Ceiling(box.MaxY - box.MinY));
        if (w > 4096 || h > 4096 || (long)w * h > 16_000_000) return null;

        var bgra = _windows[0].RenderStrokesToBgra(selected, box, w, h);
        if (bgra == null) return null;
        return ExportFormats.Encode("ocr.png", bgra, w, h, 0, out _);
    }

    /// <summary>模型有时把"没识别到"回成 [] / {}，不能当文字建框。</summary>
    private static bool IsEmptyOcrLine(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return true;
        string t = s.Trim();
        return t is "[]" or "{}" or "null" or "None";
    }

    private static string Clip(string s, int n)    {
        s = (s ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
        return s.Length <= n ? s : s.Substring(0, n) + "…";
    }
}
