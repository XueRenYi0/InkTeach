// [职责] 本地命名管道（NamedPipe）按行 JSON 帧通信封装（宿主与插件通用）。

using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace InkPlugin.Sdk;

/// <summary>轻量按行 JSON 命名管道会话（双工请求/响应 + 单向事件）。</summary>
public sealed class PluginPipeSession : IDisposable
{
    private readonly PipeStream _pipe;
    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly ConcurrentDictionary<string, TaskCompletionSource<PluginIpcMessage>> _pending = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly Func<PluginIpcMessage, Task<PluginIpcMessage>> _onRequest;
    private readonly Action<PluginIpcMessage> _onEvent;
    private Task _readLoop;
    private int _disposed;

    public PluginPipeSession(
        PipeStream pipe,
        Func<PluginIpcMessage, Task<PluginIpcMessage>> onRequest = null,
        Action<PluginIpcMessage> onEvent = null)
    {
        _pipe = pipe ?? throw new ArgumentNullException(nameof(pipe));
        _onRequest = onRequest;
        _onEvent = onEvent;
        var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        _reader = new StreamReader(pipe, utf8NoBom, detectEncodingFromByteOrderMarks: false, bufferSize: 8192, leaveOpen: true);
        _writer = new StreamWriter(pipe, utf8NoBom, bufferSize: 8192, leaveOpen: true) { AutoFlush = true };
    }

    public bool IsConnected => _pipe.IsConnected && Volatile.Read(ref _disposed) == 0;

    public void StartReading()
    {
        _readLoop ??= Task.Run(() => ReadLoopAsync(_cts.Token));
    }

    public async Task<PluginIpcMessage> SendRequestAsync(
        string method,
        string payloadJson = "",
        TimeSpan? timeout = null,
        CancellationToken ct = default)
    {
        string id = Guid.NewGuid().ToString("N");
        var tcs = new TaskCompletionSource<PluginIpcMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = tcs;

        try
        {
            var msg = new PluginIpcMessage
            {
                Id = id,
                Type = "request",
                Method = method ?? "",
                PayloadJson = payloadJson ?? "",
            };
            await WriteMessageAsync(msg, ct).ConfigureAwait(false);

            using var link = CancellationTokenSource.CreateLinkedTokenSource(ct, _cts.Token);
            if (timeout.HasValue) link.CancelAfter(timeout.Value);

            using var reg = link.Token.Register(() => tcs.TrySetCanceled(link.Token));
            return await tcs.Task.ConfigureAwait(false);
        }
        finally
        {
            _pending.TryRemove(id, out _);
        }
    }

    public Task SendEventAsync(string method, string payloadJson = "", CancellationToken ct = default)
    {
        var msg = new PluginIpcMessage
        {
            Id = Guid.NewGuid().ToString("N"),
            Type = "event",
            Method = method ?? "",
            PayloadJson = payloadJson ?? "",
        };
        return WriteMessageAsync(msg, ct);
    }

    private async Task WriteMessageAsync(PluginIpcMessage msg, CancellationToken ct)
    {
        if (Volatile.Read(ref _disposed) != 0) throw new ObjectDisposedException(nameof(PluginPipeSession));
        string line = JsonSerializer.Serialize(msg, PluginJsonContext.Compact.PluginIpcMessage);
        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await _writer.WriteLineAsync(line.AsMemory(), ct).ConfigureAwait(false);
            await _writer.FlushAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private async Task ReadLoopAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested && _pipe.IsConnected)
            {
                string line = await _reader.ReadLineAsync(ct).ConfigureAwait(false);
                if (line == null) break;
                if (string.IsNullOrWhiteSpace(line)) continue;

                PluginIpcMessage msg;
                try
                {
                    msg = JsonSerializer.Deserialize(line, PluginJsonContext.Compact.PluginIpcMessage);
                }
                catch
                {
                    /* 有意忽略：坏帧跳过，保持会话不因单条畸形 JSON 崩溃 */
                    continue;
                }
                if (msg == null) continue;

                if (string.Equals(msg.Type, "response", StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrEmpty(msg.Id) && _pending.TryRemove(msg.Id, out var tcs))
                        tcs.TrySetResult(msg);
                    continue;
                }

                if (string.Equals(msg.Type, "event", StringComparison.OrdinalIgnoreCase))
                {
                    _onEvent?.Invoke(msg);
                    continue;
                }

                if (string.Equals(msg.Type, "request", StringComparison.OrdinalIgnoreCase))
                    _ = HandleIncomingRequestAsync(msg, ct);
            }
        }
        catch (OperationCanceledException)
        {
            /* 有意忽略：会话关闭取消读循环 */
        }
        catch
        {
            /* 有意忽略：管道对端断开退出读循环 */
        }
        finally
        {
            foreach (var kv in _pending)
            {
                if (_pending.TryRemove(kv.Key, out var tcs))
                    tcs.TrySetException(new IOException("插件管道连接已断开"));
            }
        }
    }

    private async Task HandleIncomingRequestAsync(PluginIpcMessage req, CancellationToken ct)
    {
        PluginIpcMessage resp;
        try
        {
            resp = _onRequest != null
                ? await _onRequest(req).ConfigureAwait(false)
                : new PluginIpcMessage { Error = $"不支持的方法：{req.Method}" };
        }
        catch (Exception ex)
        {
            resp = new PluginIpcMessage { Error = ex.Message };
        }

        resp ??= new PluginIpcMessage();
        resp.Id = req.Id;
        resp.Type = "response";
        resp.Method = req.Method;
        try { await WriteMessageAsync(resp, ct).ConfigureAwait(false); }
        catch { /* 有意忽略：回包时管道已关闭 */ }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        try { _cts.Cancel(); } catch { /* 有意忽略：Dispose 收尾 */ }
        try { _reader.Dispose(); } catch { /* 有意忽略：Dispose 收尾 */ }
        try { _writer.Dispose(); } catch { /* 有意忽略：Dispose 收尾 */ }
        try { _pipe.Dispose(); } catch { /* 有意忽略：Dispose 收尾 */ }
        try { _writeLock.Dispose(); } catch { /* 有意忽略：Dispose 收尾 */ }
        try { _cts.Dispose(); } catch { /* 有意忽略：Dispose 收尾 */ }
    }
}

/// <summary>管道服务端与客户端连接工厂。</summary>
public static class PluginPipeTransport
{
    public static async Task<PluginPipeSession> AcceptServerAsync(
        string pipeName,
        Func<PluginIpcMessage, Task<PluginIpcMessage>> onRequest = null,
        Action<PluginIpcMessage> onEvent = null,
        CancellationToken ct = default)
    {
        var server = new NamedPipeServerStream(
            pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        try
        {
            await server.WaitForConnectionAsync(ct).ConfigureAwait(false);
            var session = new PluginPipeSession(server, onRequest, onEvent);
            session.StartReading();
            return session;
        }
        catch
        {
            server.Dispose();
            throw;
        }
    }

    public static async Task<PluginPipeSession> ConnectClientAsync(
        string pipeName,
        TimeSpan timeout,
        Func<PluginIpcMessage, Task<PluginIpcMessage>> onRequest = null,
        Action<PluginIpcMessage> onEvent = null,
        CancellationToken ct = default)
    {
        var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        try
        {
            int ms = Math.Max(100, (int)timeout.TotalMilliseconds);
            await client.ConnectAsync(ms, ct).ConfigureAwait(false);
            var session = new PluginPipeSession(client, onRequest, onEvent);
            session.StartReading();
            return session;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }
}
