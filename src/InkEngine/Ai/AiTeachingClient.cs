// [职责] 教学高阶 AI 能力客户端：原图配图坐标提取与纯内存 BGRA 裁切、同类变式题生成、分步讲题/批改找错。
// [测试] --unittest Ai

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace InkEngine;

internal readonly struct AiFigureBox
{
    public readonly float X0, Y0, X1, Y1;

    public AiFigureBox(float x0, float y0, float x1, float y1)
    {
        X0 = x0; Y0 = y0; X1 = x1; Y1 = y1;
    }

    public bool Valid => X1 > X0 + 0.03f && Y1 > Y0 + 0.03f;
}

/// <summary>
/// 教学向 AI 扩展能力（全部复用 <see cref="AiHttpClient"/>，100% NativeAOT 零反射）：
///   1. 识别题卡自动带原配图：解析 `[FIG: x0,y0,x1,y1]` 并直接做 BGRA 字节裁切（零 GDI+ / 零 SkiaSharp）；
///   2. 一键变式题：围绕原题考点生成 2 道换数/换条件的同类巩固题卡（答案默认折叠）；
///   3. 分步讲题 / 批改找错：生成 ① 破题思路 → ② 关键步骤 → ③ 最终结论与易错点；若图含学生手写作答则自动定位错步。
/// </summary>
internal static class AiTeachingClient
{
    internal sealed class TeachingResult
    {
        public bool Ok;
        public string Error = "";
        public string Title = "";
        public readonly List<AiQuestionClient.CardItem> Items = new();
        public double Seconds;
    }

    private static readonly Regex FigTagRegex = new(
        @"\[\s*FIG\s*[:：]\s*([0-9]+(?:\.[0-9]+)?)\s*[,，\s]+\s*([0-9]+(?:\.[0-9]+)?)\s*[,，\s]+\s*([0-9]+(?:\.[0-9]+)?)\s*[,，\s]+\s*([0-9]+(?:\.[0-9]+)?)\s*\]",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// 从 OCR 文本中提取所有 `[FIG: x0,y0,x1,y1]`（同时兼容 0..1 与 0..1000 归一化坐标），
    /// 并返回剥离标记后的干净文本。
    /// </summary>
    internal static List<AiFigureBox> ExtractFigureBoxes(string rawText, out string cleanedText)
    {
        var list = new List<AiFigureBox>();
        if (string.IsNullOrEmpty(rawText))
        {
            cleanedText = "";
            return list;
        }
        cleanedText = FigTagRegex.Replace(rawText, m =>
        {
            if (TryParseCoord(m.Groups[1].Value, out float x0)
                && TryParseCoord(m.Groups[2].Value, out float y0)
                && TryParseCoord(m.Groups[3].Value, out float x1)
                && TryParseCoord(m.Groups[4].Value, out float y1))
            {
                // 兼容 Qwen-VL / Gemini 的 0..1000 坐标口径
                float maxV = MathF.Max(MathF.Max(x0, y0), MathF.Max(x1, y1));
                if (maxV > 1.5f)
                {
                    float div = maxV <= 100.5f ? 100f : 1000f;
                    x0 /= div; y0 /= div; x1 /= div; y1 /= div;
                }
                x0 = Math.Clamp(x0, 0f, 1f);
                y0 = Math.Clamp(y0, 0f, 1f);
                x1 = Math.Clamp(x1, 0f, 1f);
                y1 = Math.Clamp(y1, 0f, 1f);
                if (x0 > x1) (x0, x1) = (x1, x0);
                if (y0 > y1) (y0, y1) = (y1, y0);
                var box = new AiFigureBox(x0, y0, x1, y1);
                if (box.Valid && !(box.X1 - box.X0 > 0.96f && box.Y1 - box.Y0 > 0.96f))
                    list.Add(box);
            }
            return "";
        }).Trim();
        return list;
    }

    private static bool TryParseCoord(string s, out float value)
        => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
           && float.IsFinite(value);

    /// <summary>纯内存 BGRA 像素裁切（带 2% 呼吸留白，零 GDI+ / 零 SkiaSharp）。</summary>
    internal static ImageData CropFigure(ImageData src, AiFigureBox box)
    {
        if (src?.Bgra == null || src.Width < 16 || src.Height < 16 || !box.Valid) return null;
        float padX = 0.02f, padY = 0.02f;
        int x0 = Math.Clamp((int)MathF.Floor((box.X0 - padX) * src.Width), 0, src.Width - 1);
        int y0 = Math.Clamp((int)MathF.Floor((box.Y0 - padY) * src.Height), 0, src.Height - 1);
        int x1 = Math.Clamp((int)MathF.Ceiling((box.X1 + padX) * src.Width), x0 + 1, src.Width);
        int y1 = Math.Clamp((int)MathF.Ceiling((box.Y1 + padY) * src.Height), y0 + 1, src.Height);
        int w = x1 - x0;
        int h = y1 - y0;
        if (w < 16 || h < 16) return null;

        byte[] dst = new byte[w * h * 4];
        int srcStride = src.Width * 4;
        int dstStride = w * 4;
        for (int row = 0; row < h; row++)
            Buffer.BlockCopy(src.Bgra, (y0 + row) * srcStride + x0 * 4, dst, row * dstStride, dstStride);
        return ImageData.AdoptPremultiplied(w, h, dst);
    }

    /// <summary>一键变式题：根据选中题目文本或图片生成 2 道同类变式题卡。</summary>
    internal static async Task<TeachingResult> GenerateVariantsAsync(
        string sourceText, byte[] sourcePng, OcrClient.OcrConfig cfg, CancellationToken ct)
    {
        var res = new TeachingResult { Title = "✨ 同类变式题" };
        if (cfg == null || !cfg.IsConfigured)
        {
            res.Error = "未配置 AI API";
            return res;
        }
        if (string.IsNullOrWhiteSpace(sourceText) && (sourcePng == null || sourcePng.Length == 0))
        {
            res.Error = "没有可生成变式题的内容";
            return res;
        }

        string sys = "你是中国中学数学特级教师。只输出一个合法 JSON 对象，不要 markdown 代码块，不要多余解释。";
        string user =
            "请根据下面的原题，命制 2 道【同类变式练习题】（保持核心考点与难度，合理更换数值、条件或问法，适合课堂当堂巩固）。\n" +
            "公式请用行内 LaTeX（包在 $...$ 里）。输出严格 JSON：\n" +
            "{\"title\":\"同类变式题\",\"items\":[{\"stem\":\"变式题干（含选项若有）\",\"answer\":\"简洁最终答案\",\"analysis\":\"先给思路再给关键步骤，不超过150字\"}]}\n" +
            (string.IsNullOrWhiteSpace(sourceText)
                ? "原题见图片。"
                : "原题：\n" + sourceText.Trim());

        string body = AiHttpClient.BuildChatBody(cfg, sys, user, sourcePng, 0.3, 3000);
        var chat = await AiHttpClient.PostChatAsync(cfg, body, 60, retryOnTimeout: true, ct).ConfigureAwait(false);
        res.Seconds = chat.Seconds;
        if (!chat.Ok)
        {
            res.Error = chat.TimedOut || chat.Cancelled ? "AI 请求超时" : chat.Error;
            return res;
        }
        return ParseTeachingResponse(chat.Content, res);
    }

    /// <summary>分步讲题 / 学生作答批改找错：输出 ①破题思路 → ②关键步骤 → ③结论与易错提醒。</summary>
    internal static async Task<TeachingResult> GenerateStepHintAsync(
        string sourceText, byte[] sourcePng, OcrClient.OcrConfig cfg, CancellationToken ct)
    {
        var res = new TeachingResult { Title = "💡 分步讲题思路" };
        if (cfg == null || !cfg.IsConfigured)
        {
            res.Error = "未配置 AI API";
            return res;
        }
        if (string.IsNullOrWhiteSpace(sourceText) && (sourcePng == null || sourcePng.Length == 0))
        {
            res.Error = "没有可讲解的内容";
            return res;
        }

        string sys = "你是中国中学数学课堂助教。只输出一个合法 JSON 对象，不要 markdown 代码块，不要多余解释。";
        string user =
            "请为老师课堂讲解准备一份【分步讲题卡片】（不一次剧透，适合分步引导）。\n" +
            "如果图片里包含学生的手写作答过程，请额外指出【哪一步错了 + 错因提示】。\n" +
            "公式请用行内 LaTeX（包在 $...$ 里）。输出严格 JSON：\n" +
            "{\"title\":\"分步讲题思路\",\"items\":[{\"stem\":\"① 破题思路与切入点（简明清晰，不直接泄露最终答案）\",\"answer\":\"③ 最终结论与易错提醒\",\"analysis\":\"② 关键推导步骤（分点列出，简练好投屏）\"}]}\n" +
            (string.IsNullOrWhiteSpace(sourceText)
                ? "题目/作答见图片。"
                : "题目内容：\n" + sourceText.Trim());

        string body = AiHttpClient.BuildChatBody(cfg, sys, user, sourcePng, 0.2, 2600);
        var chat = await AiHttpClient.PostChatAsync(cfg, body, 60, retryOnTimeout: true, ct).ConfigureAwait(false);
        res.Seconds = chat.Seconds;
        if (!chat.Ok)
        {
            res.Error = chat.TimedOut || chat.Cancelled ? "AI 请求超时" : chat.Error;
            return res;
        }
        return ParseTeachingResponse(chat.Content, res);
    }

    internal static TeachingResult ParseTeachingResponse(string content, TeachingResult res)
    {
        try
        {
            string json = AiHttpClient.ExtractJson(content);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                if (root.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(t.GetString()))
                    res.Title = t.GetString().Trim();
                if (root.TryGetProperty("items", out var arr) && arr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var e in arr.EnumerateArray())
                    {
                        if (e.ValueKind != JsonValueKind.Object) continue;
                        string stem = ReadStr(e, "stem");
                        if (string.IsNullOrWhiteSpace(stem)) continue;
                        res.Items.Add(new AiQuestionClient.CardItem
                        {
                            Stem = stem.Trim(),
                            Answer = ReadStr(e, "answer").Trim(),
                            Analysis = ReadStr(e, "analysis").Trim(),
                        });
                    }
                }
            }
            res.Ok = res.Items.Count > 0;
            if (!res.Ok) res.Error = "模型未返回有效教学内容";
            return res;
        }
        catch (Exception ex)
        {
            res.Error = "解析教学内容失败：" + ex.Message;
            return res;
        }
    }

    private static string ReadStr(JsonElement e, string name)
        => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? (v.GetString() ?? "") : "";
}
