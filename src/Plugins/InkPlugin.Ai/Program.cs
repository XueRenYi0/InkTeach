// [职责] InkPlugin.Ai 独立插件进程入口：--selfcheck 公式验证与命名管道 IPC 服务循环。

using System.Diagnostics;
using System.Text.Json;
using InkPlugin.Sdk;
using SkiaSharp;

namespace InkPlugin.Ai;

internal static class Program
{
    private static readonly CancellationTokenSource ExitCts = new();
    private static PluginThemePayload _theme = new();

    private static async Task<int> Main(string[] args)
    {
        if (Array.IndexOf(args, "--selfcheck") >= 0)
            return RunSelfCheck();

        string pipeName = ReadArg(args, "--pipe");
        int hostPid = int.TryParse(ReadArg(args, "--host-pid"), out int pid) ? pid : 0;

        if (string.IsNullOrWhiteSpace(pipeName))
        {
            Console.WriteLine("InkPlugin.Ai 1.0.0（请由 InkTeach 宿主通过 --pipe 启动，或传 --selfcheck 自检）");
            return 0;
        }

        if (hostPid > 0) StartHostWatchdog(hostPid);

        using var session = await PluginPipeTransport.ConnectClientAsync(
            pipeName, TimeSpan.FromSeconds(10), HandleRequestAsync, HandleEvent, ExitCts.Token)
            .ConfigureAwait(false);

        await session.SendEventAsync(PluginIpcMethods.Ready, "{\"plugin\":\"ai\",\"version\":\"1.0.0\"}", ExitCts.Token)
            .ConfigureAwait(false);

        try
        {
            while (!ExitCts.IsCancellationRequested && session.IsConnected)
                await Task.Delay(250, ExitCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            /* 有意忽略：正常退出信号 */
        }
        return 0;
    }

    private static int RunSelfCheck()
    {
        const string sample = @"\frac{-b \pm \sqrt{b^2-4ac}}{2a}";
        byte[] png = AiFormulaRenderer.RenderPng(sample, 22f, new SKColor(28, 32, 38, 255), 2f, out int w, out int h);
        if (png == null || png.Length < 16 || w <= 0 || h <= 0)
        {
            Console.WriteLine("FAIL: 公式渲染返回空结果");
            return 1;
        }
        bool isPng = png[0] == 0x89 && png[1] == 0x50 && png[2] == 0x4E && png[3] == 0x47;
        if (!isPng)
        {
            Console.WriteLine("FAIL: 输出字节非 PNG 头");
            return 1;
        }
        Console.WriteLine($"PASS: InkPlugin.Ai 公式渲染 {w}x{h} ({png.Length} bytes)");
        return 0;
    }

    private static Task<PluginIpcMessage> HandleRequestAsync(PluginIpcMessage req)
    {
        switch (req.Method)
        {
            case PluginIpcMethods.Ping:
                return Task.FromResult(new PluginIpcMessage
                {
                    PayloadJson = "{\"ok\":true,\"plugin\":\"ai\",\"version\":\"1.0.0\"}",
                });

            case PluginIpcMethods.ShowWindow:
                return Task.FromResult(new PluginIpcMessage
                {
                    PayloadJson = "{\"shown\":true}",
                });

            case PluginIpcMethods.HideWindow:
                return Task.FromResult(new PluginIpcMessage
                {
                    PayloadJson = "{\"hidden\":true}",
                });

            case PluginIpcMethods.SyncTheme:
                if (!string.IsNullOrWhiteSpace(req.PayloadJson))
                {
                    var t = JsonSerializer.Deserialize(req.PayloadJson, PluginJsonContext.Compact.PluginThemePayload);
                    if (t != null) _theme = t;
                }
                return Task.FromResult(new PluginIpcMessage { PayloadJson = "{\"ok\":true}" });

            case PluginIpcMethods.RenderCard:
                return Task.FromResult(RenderFormulaCard(req.PayloadJson));

            default:
                return Task.FromResult(new PluginIpcMessage { Error = $"未知方法：{req.Method}" });
        }
    }

    private static PluginIpcMessage RenderFormulaCard(string payloadJson)
    {
        string latex = string.IsNullOrWhiteSpace(payloadJson) ? "" : payloadJson.Trim();
        float fontSize = 20f;
        float scale = 2f;
        SKColor color = _theme.Dark ? new SKColor(240, 242, 246, 255) : new SKColor(28, 32, 38, 255);

        if (latex.StartsWith("{", StringComparison.Ordinal))
        {
            try
            {
                using var doc = JsonDocument.Parse(latex);
                var root = doc.RootElement;
                if (root.TryGetProperty("latex", out var lp) && lp.ValueKind == JsonValueKind.String)
                    latex = lp.GetString() ?? "";
                else if (root.TryGetProperty("text", out var tp) && tp.ValueKind == JsonValueKind.String)
                    latex = tp.GetString() ?? "";
                if (root.TryGetProperty("fontSize", out var fp) && fp.TryGetSingle(out float fs) && fs > 0f)
                    fontSize = fs;
                if (root.TryGetProperty("scale", out var sp) && sp.TryGetSingle(out float sc) && sc > 0f)
                    scale = Math.Clamp(sc, 1f, 4f);
                if (root.TryGetProperty("argb", out var cp) && cp.TryGetUInt32(out uint argb))
                    color = new SKColor(argb);
            }
            catch
            {
                /* 有意忽略：非信封 JSON 时按原始 LaTeX 文本处理 */
            }
        }

        byte[] png = AiFormulaRenderer.RenderPng(latex, fontSize, color, scale, out int w, out int h);
        if (png == null)
            return new PluginIpcMessage { Error = "公式渲染失败或内容为空" };

        var card = new PluginInsertCardPayload
        {
            PluginId = "ai",
            CardKind = "formula",
            CardId = Guid.NewGuid().ToString("N"),
            ImageBase64 = Convert.ToBase64String(png),
            LogicalWidth = w / MathF.Max(1f, scale),
            LogicalHeight = h / MathF.Max(1f, scale),
            MetadataJson = "",
        };
        return new PluginIpcMessage
        {
            PayloadJson = JsonSerializer.Serialize(card, PluginJsonContext.Compact.PluginInsertCardPayload),
        };
    }

    private static void HandleEvent(PluginIpcMessage evt)
    {
        if (string.Equals(evt.Method, PluginIpcMethods.Shutdown, StringComparison.OrdinalIgnoreCase))
            ExitCts.Cancel();
    }

    private static void StartHostWatchdog(int hostPid)
    {
        Task.Run(async () =>
        {
            try
            {
                using var p = Process.GetProcessById(hostPid);
                await p.WaitForExitAsync(ExitCts.Token).ConfigureAwait(false);
            }
            catch
            {
                /* 有意忽略：宿主已退出或不可访问时直接结束看门狗 */
            }
            ExitCts.Cancel();
        });
    }

    private static string ReadArg(string[] args, string name)
    {
        for (int i = 0; i + 1 < args.Length; i++)
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        return null;
    }
}
