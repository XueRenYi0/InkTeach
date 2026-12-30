// [职责] 统一 AI HTTP 客户端底座：手写 OpenAI 兼容请求体、自动关思考、超时重试、内容与 JSON 抽取。
// [测试] --unittest Ai

using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace InkEngine;

/// <summary>
/// 所有 AI 客户端（OCR / 识别作图 / 题卡整理）共用的唯一 HTTP 底座。
/// 只做协议层：请求体、发送、超时重试一次、从响应里抠 content / usage / 错误。
/// </summary>
internal static class AiHttpClient
{
    private static readonly HttpClient _http = new()
    {
        Timeout = TimeSpan.FromSeconds(90),
    };

    /// <summary>共享客户端（OCR 的 /models 也走它，整个进程只有这一个静态 HttpClient）。</summary>
    internal static HttpClient Http => _http;

    internal sealed class ChatResponse
    {
        public bool Ok;
        public bool TimedOut;
        public bool Cancelled;
        public int StatusCode;
        public string Raw = "";
        public string Content = "";
        public string Error = "";
        public double Seconds;
        public int PromptTokens;
        public int CompletionTokens;
    }

    private static string J(string s)
        => "\"" + JsonEncodedText.Encode(s ?? "").ToString() + "\"";

    /// <summary>
    /// 纯手写 OpenAI 兼容 /chat/completions 请求体（NativeAOT 零反射）。
    /// systemPrompt 为空时不发 system 消息；png 非空时 user content 走多模态数组。
    /// </summary>
    internal static string BuildChatBody(OcrClient.OcrConfig cfg, string systemPrompt, string userText,
                                         byte[] png, double temperature, int maxTokens)
    {
        var sb = new StringBuilder((png == null ? 0 : png.Length * 4 / 3) + 1024);
        sb.Append("{\"model\":").Append(J(cfg?.Model))
          .Append(",\"stream\":false,\"temperature\":")
          .Append(temperature.ToString("0.###", CultureInfo.InvariantCulture))
          .Append(",\"max_tokens\":").Append(maxTokens)
          .Append(",\"messages\":[");
        if (!string.IsNullOrEmpty(systemPrompt))
            sb.Append("{\"role\":\"system\",\"content\":").Append(J(systemPrompt)).Append("},");
        sb.Append("{\"role\":\"user\",\"content\":");
        if (png == null)
        {
            sb.Append(J(userText));
        }
        else
        {
            sb.Append("[{\"type\":\"text\",\"text\":").Append(J(userText)).Append("},")
              .Append("{\"type\":\"image_url\",\"image_url\":{\"url\":\"data:image/png;base64,")
              .Append(Convert.ToBase64String(png)).Append("\"}}]");
        }
        sb.Append("}]");

        string think = (cfg?.Thinking ?? "auto").Trim().ToLowerInvariant();
        string host = (cfg?.BaseUrl ?? "").ToLowerInvariant();
        if (think == "auto")
            think = (host.Contains("deepseek") || host.Contains("bigmodel") ||
                     host.Contains("volces") || host.Contains("ark.cn"))
                    ? "disabled" : "none";
        if (think == "disabled")
            sb.Append(",\"thinking\":{\"type\":\"disabled\"}");
        else if (think == "low")
            sb.Append(",\"reasoning_effort\":\"low\"");
        // none：不额外发字段。
        sb.Append('}');
        return sb.ToString();
    }

    /// <summary>发一次 GET 请求（拉取 /models 等）；失败不抛异常。</summary>
    internal static async Task<ChatResponse> GetAsync(string url, string apiKey,
                                                      int timeoutSeconds, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var res = new ChatResponse();
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, timeoutSeconds)));
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            if (!string.IsNullOrEmpty(apiKey))
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseContentRead, cts.Token)
                                       .ConfigureAwait(false);
            string raw = await resp.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
            res.StatusCode = (int)resp.StatusCode;
            res.Raw = raw;
            if (!resp.IsSuccessStatusCode)
            {
                res.Error = ShortError(raw, res.StatusCode);
                return res;
            }
            res.Ok = true;
            return res;
        }
        catch (OperationCanceledException)
        {
            res.Cancelled = ct.IsCancellationRequested;
            res.TimedOut = !res.Cancelled;
            res.Error = res.Cancelled ? "已取消" : "请求超时";
            return res;
        }
        catch (Exception ex)
        {
            res.Error = ex.Message;
            return res;
        }
        finally { res.Seconds = sw.Elapsed.TotalSeconds; }
    }

    /// <summary>
    /// 发一次 chat 请求；超时或瞬时网络异常时自动重试 1 次（用户取消不重试）。
    /// 失败不抛异常，统一放进返回值的 Error。
    /// </summary>
    internal static async Task<ChatResponse> PostChatAsync(OcrClient.OcrConfig cfg, string bodyJson,
                                                            int timeoutSeconds, bool retryOnTimeout,
                                                            CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        int attempts = retryOnTimeout ? 2 : 1;
        ChatResponse last = null;
        for (int i = 0; i < attempts; i++)
        {
            var (one, retryable) = await PostOnceAsync(cfg, bodyJson, timeoutSeconds, ct).ConfigureAwait(false);
            one.Seconds = sw.Elapsed.TotalSeconds;
            last = one;
            if (one.Ok) return one;
            if (i + 1 >= attempts || !retryable || ct.IsCancellationRequested) return one;
        }
        return last;
    }

    private static async Task<(ChatResponse Result, bool Retryable)> PostOnceAsync(
        OcrClient.OcrConfig cfg, string bodyJson, int timeoutSeconds, CancellationToken ct)
    {
        var res = new ChatResponse();
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, timeoutSeconds)));
            using var req = new HttpRequestMessage(HttpMethod.Post, cfg.Endpoint);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", cfg.Key);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            req.Content = new StringContent(bodyJson, Encoding.UTF8, "application/json");
            using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseContentRead, cts.Token)
                                       .ConfigureAwait(false);
            string raw = await resp.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
            res.StatusCode = (int)resp.StatusCode;
            res.Raw = raw;
            if (!resp.IsSuccessStatusCode)
            {
                res.Error = ShortError(raw, res.StatusCode);
                return (res, false);
            }

            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("error", out var err))
            {
                res.Error = err.ValueKind == JsonValueKind.Object &&
                            err.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String
                    ? m.GetString()
                    : "接口返回 error";
                if (string.IsNullOrWhiteSpace(res.Error)) res.Error = "接口返回 error";
                return (res, false);
            }
            string content = ExtractContent(root);
            res.Content = content ?? "";
            ReadUsage(root, res);
            if (string.IsNullOrWhiteSpace(res.Content))
            {
                res.Error = "模型没有返回 content";
                return (res, false);
            }
            res.Ok = true;
            return (res, false);
        }
        catch (OperationCanceledException)
        {
            bool userCanceled = ct.IsCancellationRequested;
            res.Cancelled = userCanceled;
            res.TimedOut = !userCanceled;
            res.Error = userCanceled ? "已取消" : "AI 请求超时";
            return (res, !userCanceled);
        }
        catch (HttpRequestException ex)
        {
            res.Error = ex.Message;
            return (res, true);
        }
        catch (IOException ex)
        {
            res.Error = ex.Message;
            return (res, true);
        }
        catch (JsonException)
        {
            res.Error = "接口返回格式错误：" + Clip(res.Raw, 120);
            return (res, false);
        }
        catch (Exception ex)
        {
            res.Error = ex.Message;
            return (res, false);
        }
    }

    private static void ReadUsage(JsonElement root, ChatResponse res)
    {
        if (root.ValueKind != JsonValueKind.Object) return;
        if (!root.TryGetProperty("usage", out var usage) || usage.ValueKind != JsonValueKind.Object) return;
        if (usage.TryGetProperty("prompt_tokens", out var pt) &&
            pt.ValueKind == JsonValueKind.Number && pt.TryGetInt32(out int p))
            res.PromptTokens = p;
        if (usage.TryGetProperty("completion_tokens", out var ct) &&
            ct.ValueKind == JsonValueKind.Number && ct.TryGetInt32(out int c))
            res.CompletionTokens = c;
    }

    internal static string ExtractContent(string rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson)) return null;
        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            return ExtractContent(doc.RootElement);
        }
        catch { /* 有意忽略：非合法 JSON 返回 null */ return null; }
    }

    internal static string ExtractContent(JsonDocument doc)
        => doc == null ? null : ExtractContent(doc.RootElement);

    internal static string ExtractContent(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object) return null;
        if (!root.TryGetProperty("choices", out var choices) ||
            choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0)
            return null;
        foreach (var c in choices.EnumerateArray())
        {
            if (c.ValueKind != JsonValueKind.Object) continue;
            if (!c.TryGetProperty("message", out var msg) || msg.ValueKind != JsonValueKind.Object) continue;
            if (!msg.TryGetProperty("content", out var content)) continue;
            return ContentText(content);
        }
        return null;
    }

    private static string ContentText(JsonElement c)
    {
        if (c.ValueKind == JsonValueKind.String) return c.GetString() ?? "";
        if (c.ValueKind != JsonValueKind.Array) return "";
        var sb = new StringBuilder();
        foreach (var part in c.EnumerateArray())
        {
            if (part.ValueKind == JsonValueKind.Object &&
                part.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String)
                sb.AppendLine(t.GetString());
        }
        return sb.ToString();
    }

    /// <summary>从模型回复里抠出 JSON 对象（去掉 ``` 围栏和前后解释）。</summary>
    internal static string ExtractJson(string s)
    {
        s = (s ?? "").Trim();
        if (s.StartsWith("```", StringComparison.Ordinal))
        {
            int nl = s.IndexOf('\n');
            if (nl >= 0) s = s[(nl + 1)..];
            int end = s.LastIndexOf("```", StringComparison.Ordinal);
            if (end >= 0) s = s[..end];
        }
        int a = s.IndexOf('{'), b = s.LastIndexOf('}');
        return a >= 0 && b > a ? s[a..(b + 1)] : s.Trim();
    }

    internal static string Clip(string s, int n)
    {
        s = (s ?? "").Replace('\n', ' ').Replace('\r', ' ').Trim();
        return s.Length <= n ? s : s.Substring(0, n) + "…";
    }

    internal static string ShortError(string raw, int status)
    {
        try
        {
            using var doc = JsonDocument.Parse(raw);
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty("error", out var err) &&
                err.ValueKind == JsonValueKind.Object &&
                err.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String)
                return $"HTTP {status}：{Clip(m.GetString(), 120)}";
        }
        catch { /* 有意忽略：读取失败走默认值（ADR-005 D5） */ }
        return $"HTTP {status}：{Clip(raw, 120)}";
    }
}
