// [职责] 把 InkTeach 注册到当前用户的“打开方式”和 PDF/PPT 右键菜单（不抢默认关联）。
// [测试] --openwithtest / 安装包右键实测

using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace InkEngine;

/// <summary>
/// 只写 HKCU，不需要管理员；**绝不改系统默认打开程序**。
///
/// 注册三层：
///   ① Applications\InkTeach.exe：Windows“打开方式/选择其他应用”列表；
///   ② .pdf/.ppt/...\OpenWithList：让旧版“打开方式”列表也出现；
///   ③ SystemFileAssociations\...\shell\InkTeach：右键直接项（可关）。
/// </summary>
internal static class FileOpenWith
{
    private const string AppKey = @"Software\Classes\Applications\InkTeach.exe";
    private const string AppName = "InkTeach 批注";

    private static readonly string[] Extensions = { ".pdf", ".ppt", ".pptx", ".pps", ".ppsx" };

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

    private const int SHCNE_ASSOCCHANGED = 0x08000000;

    public static string ExePath
    {
        get
        {
            try { return Environment.ProcessPath ?? ""; }
            catch { return ""; }
        }
    }

    public static bool IsRegistered(string exePath = null)
    {
        exePath ??= ExePath;
        if (string.IsNullOrEmpty(exePath)) return false;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(AppKey + @"\shell\open\command");
            string cmd = key?.GetValue(null) as string;
            return string.Equals(cmd, CommandFor(exePath), StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    public static bool Register(string exePath, out string error)
    {
        error = null;
        if (string.IsNullOrEmpty(exePath) || !System.IO.File.Exists(exePath))
        {
            error = "找不到 InkTeach.exe";
            return false;
        }
        try
        {
            string command = CommandFor(exePath);
            using (var app = Registry.CurrentUser.CreateSubKey(AppKey, writable: true))
            {
                app.SetValue("FriendlyAppName", AppName);
                using (var types = app.CreateSubKey("SupportedTypes", writable: true))
                    foreach (var ext in Extensions) types.SetValue(ext, "");
                using (var cmd = app.CreateSubKey(@"shell\open\command", writable: true))
                    cmd.SetValue(null, command);
            }

            foreach (var ext in Extensions)
            {
                using (var list = Registry.CurrentUser.CreateSubKey(
                           $@"Software\Classes\{ext}\OpenWithList", writable: true))
                    list.SetValue("InkTeach.exe", "");

                using (var menu = Registry.CurrentUser.CreateSubKey(
                           $@"Software\Classes\SystemFileAssociations\{ext}\shell\InkTeach", writable: true))
                {
                    menu.SetValue(null, ext is ".ppt" or ".pptx" or ".pps" or ".ppsx"
                        ? "用 InkTeach 放映"
                        : "用 InkTeach 打开");
                    menu.SetValue("Icon", exePath);
                    using var cmd = menu.CreateSubKey("command", writable: true);
                    cmd.SetValue(null, command);
                }
            }
            NotifyShell();
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public static bool Unregister(out string error)
    {
        error = null;
        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(AppKey, throwOnMissingSubKey: false);
            foreach (var ext in Extensions)
            {
                try
                {
                    using var list = Registry.CurrentUser.OpenSubKey(
                        $@"Software\Classes\{ext}\OpenWithList", writable: true);
                    list?.DeleteValue("InkTeach.exe", throwOnMissingValue: false);
                }
                catch { /* 单个扩展清理失败不阻塞其它扩展 */ }

                try
                {
                    Registry.CurrentUser.DeleteSubKeyTree(
                        $@"Software\Classes\SystemFileAssociations\{ext}\shell\InkTeach",
                        throwOnMissingSubKey: false);
                }
                catch { /* 同上 */ }
            }
            NotifyShell();
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static string CommandFor(string exePath) => $"\"{exePath}\" --doc \"%1\"";

    private static void NotifyShell()
    {
        try { SHChangeNotify(SHCNE_ASSOCCHANGED, 0, IntPtr.Zero, IntPtr.Zero); }
        catch { /* shell 刷新失败不影响注册表已写入 */ }
    }
}
