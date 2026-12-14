// [职责] 右键打开方式 + 单实例文件转交自检（--shellforwardtest）。
// [测试] --shellforwardtest <pdf>

using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using InkEngine;
using Microsoft.Win32;

namespace InkTeach;

internal sealed partial class App
{
    /// <summary>
    /// 验两件 10.5.3 新增的事：
    ///   ① 只写 HKCU 的“打开方式 / 右键”注册（含命令引号、5 种扩展、右键标签），并能干净取消；
    ///   ② 第二个实例带 `--doc` 启动时，把路径经 WM_COPYDATA 转交给已运行实例并真正打开。
    /// ② 走**真子进程**，所以消息跨进程封送也一起验了。
    /// </summary>
    internal void ShellForwardTest(string sourcePath)
    {
        Console.WriteLine();
        Console.WriteLine("=== 打开方式 / 单实例转交自检（--shellforwardtest） ===");
        int pass = 0, fail = 0;
        void Check(string name, bool ok, string detail)
        {
            if (ok) pass++; else fail++;
            Console.WriteLine($"    {name,-40}{(ok ? "PASS" : "FAIL")}  {detail}");
        }

        string exe = Environment.ProcessPath ?? "";
        Check("① 读到当前 exe 路径", !string.IsNullOrEmpty(exe) && File.Exists(exe), exe);

        // 低完整性（Codex/沙箱）下系统禁止写 HKCU\Software，注册表这项只能跳过；
        // 普通桌面（中等完整性）会完整跑完注册 → 读回 → 取消。
        int il = TokenIntegrityRid();
        Console.WriteLine($"    [诊断] 进程完整性 RID={il}（8192=普通用户，4096=低完整性沙箱）");
        bool canWriteRegistry = il != 4096;
        if (!canWriteRegistry)
            Console.WriteLine("    （低完整性环境：注册表写入测试跳过；请在普通桌面复跑本项）");

        CheckFileOpenWith(Check, exe, canWriteRegistry);
        CheckSingleInstanceForward(Check, sourcePath);

        Console.WriteLine($"  合计：{pass} 通过，{fail} 失败");
        ExitCode = fail == 0 ? 0 : 1;
        _quit = true;
    }

    /// <summary>注册表部分：注册 → 核对命令/扩展/右键标签 → 取消，以及设置页命令链。</summary>
    private void CheckFileOpenWith(Action<string, bool, string> check, string exe, bool canWriteRegistry)
    {
        string existingCommand = "";
        try
        {
            using var cmd = Registry.CurrentUser.OpenSubKey(
                @"Software\Classes\Applications\InkTeach.exe\shell\open\command");
            existingCommand = cmd?.GetValue(null) as string ?? "";
        }
        catch { /* 读不到按未注册处理 */ }
        bool anyRegistered = !string.IsNullOrEmpty(existingCommand);
        bool registeredToMe = string.Equals(existingCommand, $"\"{exe}\" --doc \"%1\"",
                                            StringComparison.OrdinalIgnoreCase);
        if (!canWriteRegistry)
        {
            check("② 注册状态可读（低完整性环境，跳过写入）", true,
                  anyRegistered ? "已注册" : "未注册");
            return;
        }
        // **自检不能删掉用户已装版本的注册**：本机/开发机上可能已经指向真正的安装目录。
        if (anyRegistered && !registeredToMe)
        {
            check("② 注册状态可读（已有其他路径注册，跳过写测试）", true, existingCommand);
            return;
        }
        if (registeredToMe)
        {
            check("② 注册状态可读（本测试已注册，跳过写测试）", true, exe);
            return;
        }

        bool reg = FileOpenWith.Register(exe, out string regErr);
        check("② 注册到 HKCU", reg, regErr ?? "");
        check("③ 注册状态读回为真", FileOpenWith.IsRegistered(exe), "");

        string command = "";
        using (var cmd = Registry.CurrentUser.OpenSubKey(
                   @"Software\Classes\Applications\InkTeach.exe\shell\open\command"))
            command = cmd?.GetValue(null) as string ?? "";
        check("④ 打开命令带引号 + --doc %1", command == $"\"{exe}\" --doc \"%1\"", command);

        int types = 0;
        using (var st = Registry.CurrentUser.OpenSubKey(
                   @"Software\Classes\Applications\InkTeach.exe\SupportedTypes"))
            types = st?.ValueCount ?? 0;
        check("⑤ 支持 5 种扩展", types == 5, types + " 种");

        string pdfLabel = "", pptLabel = "";
        using (var k = Registry.CurrentUser.OpenSubKey(
                   @"Software\Classes\SystemFileAssociations\.pdf\shell\InkTeach"))
            pdfLabel = k?.GetValue(null) as string ?? "";
        using (var k = Registry.CurrentUser.OpenSubKey(
                   @"Software\Classes\SystemFileAssociations\.pptx\shell\InkTeach"))
            pptLabel = k?.GetValue(null) as string ?? "";
        check("⑥ 右键菜单标签", pdfLabel == "用 InkTeach 打开" && pptLabel == "用 InkTeach 放映",
              $"pdf={pdfLabel} pptx={pptLabel}");

        bool unreg = FileOpenWith.Unregister(out string unregErr);
        check("⑦ 取消注册且状态归零", unreg && !FileOpenWith.IsRegistered(exe), unregErr ?? "");

        // 设置页同一条命令链（UiHost → Engine）：注册 → 状态 → 重读 → 取消。
        SetFileOpenWithFromUi(true);
        check("⑦b 设置命令注册并更新 UiState",
              FileOpenWithOn && FileOpenWith.IsRegistered(exe), $"FileOpenWithOn={FileOpenWithOn}");
        check("⑦b2 用户意愿落盘为开", GetUiPref("fileOpenWith") == "1", GetUiPref("fileOpenWith") ?? "(空)");
        RefreshFileOpenWithFromUi();
        check("⑦c 设置页重读状态一致", FileOpenWithOn, $"FileOpenWithOn={FileOpenWithOn}");
        SetFileOpenWithFromUi(false);
        check("⑦d 设置命令取消并归零",
              !FileOpenWithOn && !FileOpenWith.IsRegistered(exe), $"FileOpenWithOn={FileOpenWithOn}");
        check("⑦d2 用户意愿落盘为关", GetUiPref("fileOpenWith") == "0", GetUiPref("fileOpenWith") ?? "(空)");
    }

    /// <summary>起一个真子进程把 --doc 发回本实例，验证跨进程转交与真正打开。</summary>
    private void CheckSingleInstanceForward(Action<string, bool, string> check, string sourcePath)
    {
        string exe = Environment.ProcessPath ?? "";
        string pdf = sourcePath;
        string oldRoot = DocStore.RootOverride;
        string dir = Path.Combine(SelfTestTemp.Root, "inkteach-shellforward-" + Environment.ProcessId);
        Directory.CreateDirectory(dir);
        DocStore.RootOverride = Path.Combine(dir, "docstore");
        try
        {
            if (string.IsNullOrEmpty(pdf) || !File.Exists(pdf))
            {
                // 故意用中文 + 空格目录：右键路径最常见的“看起来正常、转交后打不开”场景。
                string cnDir = Path.Combine(dir, "中文 空格");
                Directory.CreateDirectory(cnDir);
                pdf = Path.Combine(cnDir, "shellforward.pdf");
                MakePdfExportSample(pdf);
            }
            pdf = Path.GetFullPath(pdf);

            if (DocView.IsOpen) CloseDocument();
            var psi = new ProcessStartInfo(exe, "--doc \"" + pdf + "\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using (var child = Process.Start(psi))
            {
                check("⑧ 第二实例已启动", child != null, child?.Id.ToString() ?? "");
                bool exited = false;
                var sw = Stopwatch.StartNew();
                // **必须一边等一边泵消息**：子进程的 WM_COPYDATA 是同步发送，
                // 我们这条线程不泵消息它就永远等在那儿（测试会假超时）。
                while (child != null && sw.ElapsedMilliseconds < 20000)
                {
                    PumpMessages();
                    if (child.HasExited) { exited = true; break; }
                    Thread.Sleep(15);
                }
                check("⑨ 第二实例 20 秒内退出", exited,
                      exited ? sw.ElapsedMilliseconds + " ms" : "仍在运行");
                if (exited)
                    check("⑩ 第二实例退出码 0", child.ExitCode == 0, "exit=" + child.ExitCode);
            }

            PumpMessages();
            string opened = string.IsNullOrEmpty(DocPath) ? "" : Path.GetFullPath(DocPath);
            check("⑪ 文件已在运行实例里打开",
                  DocView.IsOpen && opened.Equals(pdf, StringComparison.OrdinalIgnoreCase), opened);
            check("⑫ 页数正确", DocView.Count > 0, DocView.Count + " 页");
        }
        finally
        {
            if (DocView.IsOpen) CloseDocument();
            DocStore.RootOverride = oldRoot;
            try { Directory.Delete(dir, recursive: true); } catch { /* 测试清理失败不影响判据 */ }
        }
    }

    [System.Runtime.InteropServices.DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

    [System.Runtime.InteropServices.DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool GetTokenInformation(IntPtr token, int cls, IntPtr info, int len, out int ret);

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    /// <summary>当前进程的完整性级别 RID（8192=中、4096=低、12288=高）；读不到返回 -1。</summary>
    private static int TokenIntegrityRid()
    {
        IntPtr token = IntPtr.Zero;
        IntPtr buf = IntPtr.Zero;
        try
        {
            if (!OpenProcessToken(GetCurrentProcess(), 0x0008, out token)) return -1;
            GetTokenInformation(token, 25, IntPtr.Zero, 0, out int need);
            buf = System.Runtime.InteropServices.Marshal.AllocHGlobal(need);
            if (!GetTokenInformation(token, 25, buf, need, out _)) return -1;
            // TOKEN_MANDATORY_LABEL { SID_AND_ATTRIBUTES { PSID Sid; DWORD Attributes; } }
            IntPtr sid = System.Runtime.InteropServices.Marshal.ReadIntPtr(buf);
            byte subCount = System.Runtime.InteropServices.Marshal.ReadByte(sid, 1);
            return System.Runtime.InteropServices.Marshal.ReadInt32(sid, 8 + (subCount - 1) * 4);
        }
        catch { return -1; }
        finally
        {
            if (buf != IntPtr.Zero) System.Runtime.InteropServices.Marshal.FreeHGlobal(buf);
            if (token != IntPtr.Zero) CloseHandle(token);
        }
    }
}
