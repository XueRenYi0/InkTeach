// [职责] 自动更新单元测试：加速站前缀拼接、防缓存请求头、多源等待最高版本一步直达。
// [测试] --unittest Update_

using System.Net;
using System.Net.Sockets;
using System.Text;
using InkEngine;

namespace InkTeach;

internal static class UnitTestsUpdate
{
    public static void Update_ProbeUrl_PrependsAcceleratorPrefix()
    {
        const string raw = "https://raw.githubusercontent.com/XueRenYi0/InkTeach/main/update.json";
        string proxied = UpdateFeed.BuildProbeUrl(("https://gh-proxy.com/", raw, true));
        Check.Equal("https://gh-proxy.com/" + raw, proxied);

        string direct = UpdateFeed.BuildProbeUrl(("", raw, false));
        Check.Equal(raw, direct);
    }

    public static void Update_ManifestRequest_HasNoCacheHeadersAndCacheBuster()
    {
        using var r1 = UpdateFeed.BuildManifestRequest("https://example.com/update.json");
        Check.True(r1.RequestUri != null && r1.RequestUri.Query.StartsWith("?t=", StringComparison.Ordinal),
            "无参数 URL 应拼 ?t=");
        Check.True(r1.Headers.CacheControl is { NoCache: true, NoStore: true }
                   && r1.Headers.CacheControl.MaxAge == TimeSpan.Zero,
            "应带 Cache-Control: no-cache, no-store, max-age=0");
        Check.True(r1.Headers.Pragma.ToString().Contains("no-cache", StringComparison.OrdinalIgnoreCase),
            "应带 Pragma: no-cache");

        using var r2 = UpdateFeed.BuildManifestRequest("https://gitcode.com/api/v5/raw/update.json?ref=main");
        Check.True(r2.RequestUri != null && r2.RequestUri.Query.Contains("&t=", StringComparison.Ordinal),
            "已有查询参数 URL 应拼 &t=");
    }

    public static void Update_FetchBest_WaitsForSlowerLatestAndJumpsDirectly()
    {
        int port = PickFreeLoopbackPort();
        string baseUrl = $"http://127.0.0.1:{port}/";
        using var listener = new HttpListener();
        listener.Prefixes.Add(baseUrl);
        listener.Start();

        var cts = new CancellationTokenSource();
        var server = Task.Run(async () =>
        {
            while (!cts.IsCancellationRequested)
            {
                HttpListenerContext ctx;
                try { ctx = await listener.GetContextAsync(); }
                catch { break; /* 监听关闭时退出 */ }

                _ = Task.Run(async () =>
                {
                    try
                    {
                        string path = ctx.Request.Url?.AbsolutePath ?? "";
                        string json;
                        if (path.EndsWith("/stale.json", StringComparison.Ordinal))
                        {
                            json = """{"version":"11.4.6","url":"https://example.com/11.4.6.zip","sha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"}""";
                        }
                        else if (path.EndsWith("/latest.json", StringComparison.Ordinal))
                        {
                            // 超过旧 2.5s SettleMs 阈值，确保不会在慢源返回前被提前截断到中间版
                            await Task.Delay(2700, cts.Token);
                            json = """{"version":"11.4.8","url":"https://example.com/11.4.8.zip","sha256":"bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb"}""";
                        }
                        else
                        {
                            ctx.Response.StatusCode = 404;
                            ctx.Response.Close();
                            return;
                        }
                        byte[] bytes = Encoding.UTF8.GetBytes(json);
                        ctx.Response.ContentType = "application/json";
                        ctx.Response.ContentLength64 = bytes.Length;
                        await ctx.Response.OutputStream.WriteAsync(bytes, 0, bytes.Length, cts.Token);
                        ctx.Response.Close();
                    }
                    catch { /* 测试停止时忽略连接中断 */ }
                });
            }
        });

        var oldSources = UpdateFeed.Sources;
        var oldUrl = UpdateFeed.Url;
        try
        {
            UpdateFeed.Url = "";
            UpdateFeed.Sources = new[]
            {
                ("", baseUrl + "stale.json", true),
                (baseUrl + "proxy/", "latest.json", true),
            };
            var m = UpdateFeed.FetchBest("11.4.5", out string used, out string err, out _);
            Check.True(m != null, "FetchBest 应成功返回清单：" + err);
            Check.Equal("11.4.8", m.Version);
            Check.True(used != null && used.Contains("/proxy/latest.json", StringComparison.Ordinal),
                "应采用带加速前缀的最新源：" + used);
        }
        finally
        {
            UpdateFeed.Sources = oldSources;
            UpdateFeed.Url = oldUrl;
            cts.Cancel();
            try { listener.Stop(); } catch { /* 清理监听 */ }
            try { server.Wait(1000); } catch { /* 等待服务线程退出 */ }
        }
    }

    private static int PickFreeLoopbackPort()
    {
        using var tcp = new TcpListener(IPAddress.Loopback, 0);
        tcp.Start();
        return ((IPEndPoint)tcp.LocalEndpoint).Port;
    }
}
