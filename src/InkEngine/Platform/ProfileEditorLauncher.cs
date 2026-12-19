// [职责] 独立界面配置编辑器（InkTeachProfileEditor.exe）的路径解析、--profiles 参数拼装与 fail-soft 启动。
using System.Diagnostics;
using System.IO;

namespace InkEngine;

/// <summary>
/// 产品打开独立界面配置编辑器（Avalonia）的唯一入口：
///   · exe 优先找与 InkTeach.exe 同目录的 InkTeachProfileEditor.exe，其次找同目录下 editor\InkTeachProfileEditor.exe；
///   · profiles 根目录固定为产品设置文件同目录下的 profiles\（与界面 Profile 存储一致）；
///   · 启动走 ShellExecute，找不到 / 失败只记日志并返回 false，不影响主程序。
/// </summary>
public static class ProfileEditorLauncher
{
    public const string ExeName = "InkTeachProfileEditor.exe";

    /// <summary>
    /// 解析编辑器 exe 路径：先找产品 exe 同目录，再找 &lt;dir&gt;\editor\；
    /// 两处都不存在时返回同目录路径（供启动时报错用）。<paramref name="processPath"/> 仅测试用/可空。
    /// </summary>
    public static string ResolveExePath(string processPath = null)
    {
        string path = string.IsNullOrEmpty(processPath) ? Environment.ProcessPath : processPath;
        string dir = string.IsNullOrEmpty(path) ? null : Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(dir)) dir = AppContext.BaseDirectory;
        string beside = Path.Combine(dir, ExeName);
        if (File.Exists(beside)) return beside;
        string nested = Path.Combine(dir, "editor", ExeName);
        return File.Exists(nested) ? nested : beside;
    }

    /// <summary>
    /// 由产品 settings.json 路径推出 Profile 存储根目录：&lt;settingsDir&gt;\profiles。
    /// 空路径回落到产品默认目录（%APPDATA%\InkTeach\profiles）。
    /// </summary>
    public static string ResolveProfilesRoot(string settingsPath)
    {
        if (!string.IsNullOrWhiteSpace(settingsPath))
        {
            string dir = Path.GetDirectoryName(settingsPath);
            if (!string.IsNullOrEmpty(dir))
                return Path.GetFullPath(Path.Combine(dir, "profiles"));
        }
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "InkTeach", "profiles");
    }

    /// <summary>拼装命令行：始终带 --profiles "&lt;root&gt;"；<paramref name="extraArgs"/> 仅自检追加。</summary>
    public static string BuildArguments(string profilesRoot, string extraArgs = null)
    {
        string args = "--profiles \"" + (profilesRoot ?? "") + "\"";
        return string.IsNullOrWhiteSpace(extraArgs) ? args : args + " " + extraArgs;
    }

    /// <summary>启动编辑器；返回 false 时 <paramref name="error"/> 是可读原因（不抛异常）。</summary>
    public static bool TryLaunch(string exePath, string profilesRoot, out string error,
                                 Action<string> log = null, string extraArgs = null)
    {
        error = "";
        try
        {
            if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
            {
                error = "找不到独立界面配置编辑器：" + (exePath ?? "(未解析)");
                log?.Invoke("[界面配置] " + error + "（应放在 InkTeach.exe 同目录或 editor\\ 子目录）");
                return false;
            }
            string args = BuildArguments(profilesRoot, extraArgs);
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = args,
                UseShellExecute = true,
            };
            Process.Start(psi)?.Dispose();
            log?.Invoke("[界面配置] 已打开编辑器：" + exePath + " " + args);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            log?.Invoke("[界面配置] 启动编辑器失败：" + ex.Message);
            return false;
        }
    }
}
