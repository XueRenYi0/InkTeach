// [职责] L2 自检 --profileeditorprobe：验证编辑器 exe/profiles 解析，并拉起 InkTeachProfileEditor.exe --smoke 验证 smoke.json。
// [测试] --profileeditorprobe [编辑器exe或目录] [临时目录]
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using InkEngine;

namespace InkTeach;

internal static class ProfileEditorProbe
{
    public static int Run(string[] args)
    {
        int passed = 0, failed = 0;
        void Ok(bool cond, string name, string detail = "")
        {
            if (cond) { passed++; Console.WriteLine("PASS " + name + (detail.Length > 0 ? "  " + detail : "")); }
            else { failed++; Console.WriteLine("FAIL " + name + (detail.Length > 0 ? "  " + detail : "")); }
        }

        // 1) 纯路径/参数解析（与 UnitTests 同一份 helper）
        string sample = Path.Combine(SelfTestTemp.Root, "probe-shared", "InkTeach.exe");
        string resolvedExe = ProfileEditorLauncher.ResolveExePath(sample);
        Ok(resolvedExe == Path.Combine(Path.GetDirectoryName(sample), ProfileEditorLauncher.ExeName),
            "resolve.exe.same-dir", resolvedExe);
        string settings = Path.Combine(SelfTestTemp.Root, "probe-roaming", "settings.json");
        string resolvedRoot = ProfileEditorLauncher.ResolveProfilesRoot(settings);
        Ok(string.Equals(resolvedRoot, Path.GetFullPath(Path.Combine(Path.GetDirectoryName(settings), "profiles")),
                StringComparison.OrdinalIgnoreCase),
            "resolve.profiles.from-settings", resolvedRoot);
        string plainArgs = ProfileEditorLauncher.BuildArguments(resolvedRoot);
        Ok(plainArgs == "--profiles \"" + resolvedRoot + "\"", "arguments.profiles", plainArgs);

        // 2) 找编辑器 exe：显式参数 > 环境变量 > 产品同目录解析 > 开发期相对路径（仅本探针）
        string exe = ResolveProbeExe(args);
        if (string.IsNullOrEmpty(exe))
        {
            Ok(false, "editor.exe.found",
                "未找到 " + ProfileEditorLauncher.ExeName + "（先 build spikes\\AvaloniaProfileSpike -c Release，或作为第 2 参数传入）");
            Console.WriteLine($"profileeditorprobe: {passed} passed / {failed} failed");
            return 1;
        }
        Ok(true, "editor.exe.found", exe);

        // 3) 真实拉起 --smoke（临时目录、等待退出、超时强杀；不依赖交互）
        bool explicitTemp = args.Length > 2 && !args[2].StartsWith("--", StringComparison.Ordinal);
        string tempBase = explicitTemp
            ? Path.GetFullPath(args[2])
            : Path.Combine(SelfTestTemp.Root, "inkteach-profileeditorprobe-" + Guid.NewGuid().ToString("N")[..8]);
        string smokeDir = Path.Combine(tempBase, "smoke");
        string profilesRoot = Path.Combine(smokeDir, "profiles-store"); // 与编辑器 --smoke 内置断言同路径
        string smokeArgs = ProfileEditorLauncher.BuildArguments(
            profilesRoot, "--smoke \"" + smokeDir + "\"");
        Directory.CreateDirectory(tempBase);
        try
        {
            bool ran = TryRunEditor(exe, smokeArgs, 60000, out int exitCode, out string runErr);
            Ok(ran && exitCode == 0, "editor.smoke.exit", $"exit={exitCode} {runErr}");
            string smokeJson = Path.Combine(smokeDir, "smoke.json");
            bool smokeExists = File.Exists(smokeJson);
            bool smokePassed = false;
            string detail = "missing " + smokeJson;
            if (smokeExists)
            {
                detail = "";
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(smokeJson));
                    smokePassed = doc.RootElement.TryGetProperty("passed", out var p)
                                  && p.ValueKind == JsonValueKind.True;
                    detail = "passed=" + smokePassed + " path=" + smokeJson;
                }
                catch (Exception ex)
                {
                    detail = "smoke.json parse error: " + ex.Message;
                }
            }
            Ok(smokeExists && smokePassed, "editor.smoke.json", detail);
        }
        finally
        {
            if (!explicitTemp)
            {
                try { if (Directory.Exists(tempBase)) Directory.Delete(tempBase, true); }
                catch (Exception ex) { Console.WriteLine("cleanup skipped: " + ex.Message); }
            }
        }

        Console.WriteLine($"profileeditorprobe: {passed} passed / {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    private static string ResolveProbeExe(string[] args)
    {
        if (args.Length > 1 && !args[1].StartsWith("--", StringComparison.Ordinal))
        {
            string given = Path.GetFullPath(args[1]);
            if (Directory.Exists(given)) given = Path.Combine(given, ProfileEditorLauncher.ExeName);
            return File.Exists(given) ? given : null;
        }
        string env = Environment.GetEnvironmentVariable("INKTEACH_PROFILE_EDITOR_EXE");
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(env)) return Path.GetFullPath(env);
        string beside = ProfileEditorLauncher.ResolveExePath();
        if (File.Exists(beside)) return beside;
        return FindDevExe();
    }

    /// <summary>仅探针用：从当前目录/AppContext 向上找仓库内的开发构建产物（不含任何绝对盘符路径）。</summary>
    private static string FindDevExe()
    {
        string[] rels =
        {
            @"spikes\AvaloniaProfileSpike\bin\Release\net10.0-windows\InkTeachProfileEditor.exe",
            @"spikes\AvaloniaProfileSpike\bin\Release\net10.0-windows\win-x64\InkTeachProfileEditor.exe",
            @"spikes\AvaloniaProfileSpike\bin\Release\net10.0-windows\win-x64\publish\InkTeachProfileEditor.exe",
        };
        foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var dir = new DirectoryInfo(start);
            for (int depth = 0; depth < 12 && dir != null; depth++, dir = dir.Parent)
            {
                foreach (string rel in rels)
                {
                    string candidate = Path.Combine(dir.FullName, rel);
                    if (File.Exists(candidate)) return candidate;
                }
            }
        }
        return null;
    }

    private static bool TryRunEditor(string exe, string arguments, int timeoutMs,
                                     out int exitCode, out string error)
    {
        exitCode = -1;
        error = "";
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using var p = Process.Start(psi);
            if (p == null) { error = "Process.Start 返回 null"; return false; }
            var stdout = p.StandardOutput.ReadToEndAsync();
            var stderr = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutMs))
            {
                try { p.Kill(entireProcessTree: true); }
                catch (Exception ex) { error = "超时强杀失败：" + ex.Message; }
                p.WaitForExit(3000);
                error = (error.Length > 0 ? error + "；" : "") + $"等待 {timeoutMs}ms 超时";
                return false;
            }
            exitCode = p.ExitCode;
            if (exitCode != 0)
                error = "stderr=" + Truncate(stderr.Result) + " stdout=" + Truncate(stdout.Result);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static string Truncate(string s)
        => string.IsNullOrEmpty(s) ? "" : (s.Length <= 400 ? s.Trim() : s[..400].Trim() + "…");
}
