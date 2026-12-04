// [职责] 独立进程插件（Sidecar）懒启动、命名管道连接管理与闲置休眠回收。
// [测试] --unittest PluginProcessManager

using System.Diagnostics;
using InkPlugin.Sdk;

namespace InkEngine;

internal sealed class PluginProcessManager
{
    private sealed class RunningPlugin
    {
        public string Id = "";
        public Process Process;
        public PluginPipeSession Session;
        public long LastActiveTicks;
        public bool WindowOpen;
    }

    private readonly object _lock = new();
    private readonly Dictionary<string, RunningPlugin> _running = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>闲置休眠超时（默认 4 分钟无窗口/无交互后自动退出释放内存）。</summary>
    public TimeSpan IdleTimeout { get; set; } = TimeSpan.FromMinutes(4);

    public bool IsRunning(string pluginId)
    {
        lock (_lock)
        {
            return _running.TryGetValue(pluginId, out var r)
                && r.Process != null && !r.Process.HasExited
                && r.Session != null && r.Session.IsConnected;
        }
    }

    public async Task<(bool Ok, string Error)> EnsureStartedAsync(
        InstalledPluginInfo info,
        Action<PluginIpcMessage> onEvent = null,
        Func<PluginIpcMessage, Task<PluginIpcMessage>> onRequest = null,
        CancellationToken ct = default)
    {
        if (info == null || info.Manifest == null || info.Manifest.Kind != PluginKind.Process)
            return (false, "不是独立进程插件");

        lock (_lock)
        {
            if (_running.TryGetValue(info.Id, out var existing)
                && existing.Process != null && !existing.Process.HasExited
                && existing.Session != null && existing.Session.IsConnected)
            {
                existing.LastActiveTicks = Environment.TickCount64;
                return (true, null);
            }
        }

        string exePath = PluginPaths.ResolveSafeChild(info.Directory, info.Manifest.Entry);
        if (exePath == null || !File.Exists(exePath))
            return (false, $"找不到插件入口：{info.Manifest.Entry}");

        string pipeName = $"inkteach-plugin-{Environment.ProcessId}-{info.Id}-{Guid.NewGuid():N}";
        Process proc = null;
        PluginPipeSession session = null;
        try
        {
            using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            connectCts.CancelAfter(TimeSpan.FromSeconds(12));

            var acceptTask = PluginPipeTransport.AcceptServerAsync(pipeName, onRequest, onEvent, connectCts.Token);
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = $"--pipe \"{pipeName}\" --host-pid {Environment.ProcessId}",
                WorkingDirectory = info.Directory,
                UseShellExecute = false,
            };
            proc = Process.Start(psi);
            if (proc == null) return (false, "无法启动插件进程");

            session = await acceptTask.ConfigureAwait(false);
            lock (_lock)
            {
                CleanupExitedLocked();
                _running[info.Id] = new RunningPlugin
                {
                    Id = info.Id,
                    Process = proc,
                    Session = session,
                    LastActiveTicks = Environment.TickCount64,
                };
            }
            return (true, null);
        }
        catch (Exception ex)
        {
            try { session?.Dispose(); } catch { /* 有意忽略：失败清理 */ }
            try { if (proc != null && !proc.HasExited) proc.Kill(entireProcessTree: true); } catch { /* 有意忽略：失败清理 */ }
            return (false, "插件启动/握手失败：" + ex.Message);
        }
    }

    public async Task<PluginIpcMessage> SendRequestAsync(
        string pluginId,
        string method,
        string payloadJson = "",
        TimeSpan? timeout = null,
        CancellationToken ct = default)
    {
        PluginPipeSession session;
        lock (_lock)
        {
            if (!_running.TryGetValue(pluginId, out var r) || r.Session == null || !r.Session.IsConnected)
                throw new InvalidOperationException($"插件 {pluginId} 未运行");
            r.LastActiveTicks = Environment.TickCount64;
            session = r.Session;
        }
        return await session.SendRequestAsync(method, payloadJson, timeout ?? TimeSpan.FromSeconds(15), ct).ConfigureAwait(false);
    }

    public void MarkWindowState(string pluginId, bool open)
    {
        lock (_lock)
        {
            if (_running.TryGetValue(pluginId, out var r))
            {
                r.WindowOpen = open;
                r.LastActiveTicks = Environment.TickCount64;
            }
        }
    }

    /// <summary>纯逻辑闲置回收判定（方便单测直接断言边界）。</summary>
    public static bool ShouldReapIdle(bool windowOpen, long lastActiveTicks, long nowTicks, TimeSpan idleTimeout)
        => !windowOpen && (nowTicks - lastActiveTicks) >= (long)idleTimeout.TotalMilliseconds;

    public void ReapIdlePlugins()
    {
        List<RunningPlugin> toStop = null;
        long now = Environment.TickCount64;
        lock (_lock)
        {
            CleanupExitedLocked();
            foreach (var r in _running.Values)
            {
                if (ShouldReapIdle(r.WindowOpen, r.LastActiveTicks, now, IdleTimeout))
                {
                    toStop ??= new List<RunningPlugin>();
                    toStop.Add(r);
                }
            }
            if (toStop != null)
                foreach (var r in toStop) _running.Remove(r.Id);
        }
        if (toStop == null) return;
        foreach (var r in toStop)
            _ = StopPluginAsync(r);
    }

    public void StopPlugin(string pluginId)
    {
        RunningPlugin r = null;
        lock (_lock)
        {
            if (_running.TryGetValue(pluginId, out r))
                _running.Remove(pluginId);
        }
        if (r != null)
            StopPluginSync(r);
    }

    public void DisposeAll()
    {
        List<RunningPlugin> all;
        lock (_lock)
        {
            all = new List<RunningPlugin>(_running.Values);
            _running.Clear();
        }
        foreach (var r in all)
            StopPluginSync(r);
    }

    private void CleanupExitedLocked()
    {
        var dead = new List<string>();
        foreach (var kv in _running)
        {
            if (kv.Value.Process == null || kv.Value.Process.HasExited)
            {
                try { kv.Value.Session?.Dispose(); } catch { /* 有意忽略：清理已退出进程会话 */ }
                dead.Add(kv.Key);
            }
        }
        foreach (var id in dead) _running.Remove(id);
    }

    private static async Task StopPluginAsync(RunningPlugin r)
    {
        try
        {
            if (r.Session != null && r.Session.IsConnected)
                await r.Session.SendEventAsync(PluginIpcMethods.Shutdown).ConfigureAwait(false);
        }
        catch { /* 有意忽略：关闭通知失败则直接兜底结束进程 */ }
        await Task.Delay(400).ConfigureAwait(false);
        StopPluginSync(r);
    }

    private static void StopPluginSync(RunningPlugin r)
    {
        try { r.Session?.Dispose(); } catch { /* 有意忽略：停用清理 */ }
        try
        {
            if (r.Process != null && !r.Process.HasExited)
                r.Process.Kill(entireProcessTree: true);
        }
        catch { /* 有意忽略：进程已退出 */ }
    }
}
