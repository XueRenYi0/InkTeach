// [职责] 视频展台界面离屏出图（--doccamshow）：把展台渲染成 png/bmp，用来检查排版，不需要真相机。
// [测试] 自身即工具：InkTeach.exe --doccamshow <路径> [--state 名字] [--size 1920x1080]

using System.Numerics;
using InkEngine;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Mathematics;

namespace InkTeach;

internal sealed partial class App
{
    /// <summary>
    /// **展台界面出图**（2026-12-05）。
    ///
    /// 为什么不能用 `OffscreenShot`：那条路只画"界面层"，而展台画在**帧层**
    /// （`Overlay.Frame.cs` 里先 RenderBackground 再 RenderChrome），
    /// 用它会得到一张只有按钮、没有画面的空图。
    ///
    /// 为什么不能 `DocCam.Open()`：它切页 + 真开相机，且回调走 PostUi，
    /// 出图模式不抽 UI 队列 → `Connecting` 卡在 true。
    ///
    /// 所以：直接用窗口的 D2D context 手工走两遍渲染（背景 + 控件），再回读成图。
    /// </summary>
    private void DocCamShow(string path)
    {
        // 1) 假装插件已装（否则 UI 那一侧会把展台当"未安装"处理）
        PluginHost.Shared.IsInstalledOverride ??= id =>
            string.Equals(id, "doccam", StringComparison.OrdinalIgnoreCase);

        // 出图也走宿主的统一图标表：否则这张图里的图标是空的，验收会误判。
        InkUi.IconAtlas.Init(Gfx.D2DFactory);
        DocCamIconHook.Painter = InkUi.IconAtlas.Draw;

        var cli = Environment.GetCommandLineArgs();

        // 2) 尺寸（默认 1920×1080）
        int w = 1920, h = 1080;
        int si = Array.IndexOf(cli, "--size");
        if (si >= 0 && si + 1 < cli.Length)
        {
            var parts = cli[si + 1].Split('x', 'X');
            if (parts.Length == 2 && int.TryParse(parts[0], out int pw) && int.TryParse(parts[1], out int ph))
            {
                w = Math.Clamp(pw, 640, 3840);
                h = Math.Clamp(ph, 480, 2160);
            }
        }

        // 2b) 性能模式：--frames N 连续画 N 帧（默认 1，只出图）；--fps 30 限帧，模拟真实节奏。
        int frames = 1, fps = 0;
        int fi = Array.IndexOf(cli, "--frames");
        if (fi >= 0 && fi + 1 < cli.Length && int.TryParse(cli[fi + 1], out int nf))
            frames = Math.Clamp(nf, 1, 5000);
        int fpi = Array.IndexOf(cli, "--fps");
        if (fpi >= 0 && fpi + 1 < cli.Length && int.TryParse(cli[fpi + 1], out int nfp))
            fps = Math.Clamp(nfp, 1, 240);

        // 3) 进入展台（不走 Open，见上面注释）
        var fakeDevices = new List<DocCamDeviceInfo>
        {
            new() { Name = "2K Camera", SymbolicLink = "fake://cam0" },
            new() { Name = "USB 视频展台", SymbolicLink = "fake://cam1" },
        };
        DocCam.EnterForTest(fakeDevices, 0);

        // 4) 按 state 摆状态
        string state = "live";
        int sti = Array.IndexOf(cli, "--state");
        if (sti >= 0 && sti + 1 < cli.Length) state = cli[sti + 1];

        switch (state)
        {
            case "empty":
                DocCam.SetFakeLiveForTest(null, 0, 0);
                break;

            case "connecting":
                // 无画面 + 连接中文案
                DocCam.SetFakeLiveForTest(null, 0, 0);
                DocCam.SetConnectingForTest(true);
                break;

            case "error":
                DocCam.SetFakeLiveForTest(null, 0, 0);
                DocCam.SetStatusErrorForTest("摄像头打开失败 (0x80070005，可能正被其他应用占用或权限受限)");
                break;

            case "frozen":
                SetLiveFake(w, h);
                DocCam.ToggleFreeze();
                break;

            case "settings":
                SetLiveFake(w, h);
                DocCam.SettingsOpen = true;
                break;

            case "settings-device":
                SetLiveFake(w, h);
                DocCam.SettingsOpen = true;
                break;

            case "settings-focus":
                SetLiveFake(w, h);
                DocCam.SettingsOpen = true;
                // 造一条"对焦"属性：验证"设备支持才显示对焦行"（出图模式没有真相机）
                typeof(DocCamCamera).GetProperty("UsableProperties")?.SetValue(DocCam.Camera, new List<CamProp>
                {
                    new() { Id = 6, Name = "对焦", Min = 0, Max = 100, Step = 1, Current = 50, Caps = 3 },
                });
                break;

            case "drawer-history":
                // 2026-12-07：相册不再扫盘显示历史（用户定），这个 state 只留一个空相册，
                // 免得旧脚本报"未知 state"。
                SetLiveFake(w, h);
                DocCam.DrawerOpen = true;
                DocCam.DrawerTab = 0;
                break;

            case "menu":
                // 「菜单」整格已在 2026-12-06 三版删除（三个入口全是重复的），
                // 这个 state 保留为空实现，免得旧脚本报"未知 state"。
                SetLiveFake(w, h);
                break;

            case "palette":
                SetLiveFake(w, h);
                DocCam.Popover = DocCamPopover.Palette;
                break;

            case "shapes":
                SetLiveFake(w, h);
                DocCam.Popover = DocCamPopover.Shapes;
                break;

            case "eraser":
                SetLiveFake(w, h);
                DocCam.Popover = DocCamPopover.Eraser;
                DocCam.SelectEraser(this, pixel: true);
                break;

            case "delay":
                SetLiveFake(w, h);
                DocCam.Popover = DocCamPopover.Delay;
                break;

            case "split2":
                SetLiveFake(w, h);
                DocCam.SetLayout(DocCamLayout.Split2);
                break;

            case "zoom":
                SetLiveFake(w, h);
                DocCam.Panes[0].SetZoom(1.8f);
                break;

            case "zoomout":
                // 缩小态：验证 50% 下限和"已缩小 · 点复位"提示
                SetLiveFake(w, h);
                DocCam.Panes[0].SetZoom(0.6f);
                break;

            case "grid4":
                SetLiveFake(w, h);
                DocCam.SetLayout(DocCamLayout.Grid4);
                break;

            case "drawer-album":
                SetLiveFake(w, h);
                AddFakeSnapshots(3, w, h);
                DocCam.DrawerOpen = true;
                DocCam.DrawerTab = 0;
                break;

            case "drawer-empty":
                // 相册空态：应看到"还没有快拍照片"+ 虚线大加号卡片（照希沃）
                SetLiveFake(w, h);
                DocCam.DrawerOpen = true;
                DocCam.DrawerTab = 0;
                break;

            case "drawer-view":
                // 点开一张快拍：画面变成这张图，缩略图底部出「再次点击，回到摄像头」
                SetLiveFake(w, h);
                AddFakeSnapshots(3, w, h);
                DocCam.DrawerOpen = true;
                DocCam.DrawerTab = 0;
                if (DocCam.Snapshots.Count > 0)
                    DocCam.AssignSnapshotToPane(DocCam.Snapshots[DocCam.Snapshots.Count - 1]);
                break;

            case "drawer-many":
                // 一节课快拍上限 24 张：验证"很多"状态（滚动、序号、底部最新贴底）
                SetLiveFake(w, h);
                AddFakeSnapshots(20, w, h);
                DocCam.DrawerOpen = true;
                DocCam.DrawerTab = 0;
                break;

            case "drawer-pick":
                // 多选发白板：底部动作条变成「取消 / 发白板（N 张）」
                SetLiveFake(w, h);
                AddFakeSnapshots(4, w, h);
                DocCam.EnterSendPick();
                if (DocCam.Snapshots.Count >= 2)
                {
                    DocCam.PickedSnapshots.Add(DocCam.Snapshots[0].Id);
                    DocCam.PickedSnapshots.Add(DocCam.Snapshots[1].Id);
                }
                break;

            case "drawer-save":
                // 保存页（照希沃图一）：全选 ○ | 保存（N 张） | 取消
                SetLiveFake(w, h);
                AddFakeSnapshots(3, w, h);
                DocCam.EnterSaveMode();
                break;

            case "compare":
                // 对比教学（照希沃图二/三）：左右分屏 + 相册标"左/右"
                SetLiveFake(w, h);
                AddFakeSnapshots(3, w, h);
                DocCam.ToggleCompare();
                break;

            case "drawer-booth":
                SetLiveFake(w, h);
                DocCam.DrawerOpen = true;
                DocCam.DrawerTab = 1;
                break;

            case "live":
            default:
                // 假图按**画面区域的实际宽高**造，这样 aspect-fit 后不留黑边，
                // 出图能真实反映"画面铺满"的效果。
                SetLiveFake(w, h);
                break;
        }

        DocCam.MarkDirty();

        // 5) 直接出图。
        //
        // 注意：**不挂 UiFactory、不 SettleFrames**。
        // 试过走 --panelshow 那套（SetUiFactory + SettleFrames），在展台模式下会卡住：
        // 展台会切页 + 要帧，而 SettleFrames 只泵消息不等异步任务，两者互相等待。
        // 展台的画面和控件都不依赖 FullUi（它们是 DocCamRender 自己画的），
        // 所以直接拿窗口的 D2D context 渲染两遍就够了。
        if (WriteDocCamShot(path, w, h, clickSourceDropdown: state == "settings-device", frames: frames, fps: fps)) return;

        // 兜底：真抓屏
        ScreenProbe.SaveBmp(Path.ChangeExtension(path, ".bmp"), 0, 0, w, h);
    }

    /// <summary>展台出图主流程：建位图 → 背景 → 控件 → 回读 → 存盘。frames &gt; 1 时顺便测连续渲染耗时。</summary>
    private bool WriteDocCamShot(string path, int w, int h, bool clickSourceDropdown = false, int frames = 1, int fps = 0)
    {
        Console.WriteLine($"[doccamshow] 开始出图 {w}x{h}, windows={_windows.Count}");
        if (_windows.Count == 0) { Console.WriteLine("[doccamshow] 没有窗口，无法出图"); return false; }
        var win = _windows[0];
        var ctx = win.Context;
        if (ctx == null) { Console.WriteLine("[doccamshow] context 为空"); return false; }
        Console.WriteLine("[doccamshow] context OK，开始建位图");

        // 必须复用窗口的 ctx：DocCamRender 按引用认 ctx，换了会丢 pane 位图缓存
        var (target, cpu) = MakeOffscreen(w, h);
        if (target == null) return false;

        float unit = DpiScale * UiScale;
        try
        {
            ctx.Target = target;
            ctx.BeginDraw();
            ctx.SetDpi(96, 96);
            ctx.Transform = Matrix3x2.Identity;
            ctx.Clear(new Color4(0.20f, 0.20f, 0.20f, 1f));

            // 顺序照真实帧：先背景（画面/空态），再控件（底栏/抽屉/弹层）
            DocCam.RenderBackground(ctx, this, w, h, unit);
            DocCam.RenderChrome(ctx, this, w, h, unit);

            // 出图验收下拉：先渲染一遍拿到按钮命中区，再"点一下信号源"，最后重画一遍。
            if (clickSourceDropdown)
            {
                foreach (var b in DocCam.Buttons)
                    if (b.Id == "set.src") { b.OnClick?.Invoke(); break; }
                DocCam.RenderBackground(ctx, this, w, h, unit);
                DocCam.RenderChrome(ctx, this, w, h, unit);
            }

            if (frames > 1)
            {
                // 性能模式：第一帧已经画好，后面连续画 N-1 帧，统计 CPU 侧每帧耗时 + 进程内存。
                ctx.EndDraw();
                var sw = new System.Diagnostics.Stopwatch();
                double sum = 0, min = double.MaxValue, max = 0;
                for (int i = 1; i < frames; i++)
                {
                    sw.Restart();
                    ctx.BeginDraw();
                    ctx.Clear(new Color4(0.20f, 0.20f, 0.20f, 1f));
                    DocCam.RenderBackground(ctx, this, w, h, unit);
                    DocCam.RenderChrome(ctx, this, w, h, unit);
                    ctx.EndDraw();
                    double ms = sw.Elapsed.TotalMilliseconds;
                    sum += ms;
                    if (ms < min) min = ms;
                    if (ms > max) max = ms;
                    if (fps > 0)
                    {
                        double wait = 1000.0 / fps - ms;
                        if (wait > 0.5) System.Threading.Thread.Sleep((int)Math.Round(wait));
                    }
                }
                var proc = System.Diagnostics.Process.GetCurrentProcess();
                int n = frames - 1;
                Console.WriteLine($"[doccamperf-ui] {w}x{h} frames={n} avg={sum / n:F2}ms "
                    + $"min={min:F2} max={max:F2} fps={1000.0 / (sum / n):F1} "
                    + $"ws={proc.WorkingSet64 / 1048576.0:F1}MB peak={proc.PeakWorkingSet64 / 1048576.0:F1}MB "
                    + $"priv={proc.PrivateMemorySize64 / 1048576.0:F1}MB");
            }
            else
            {
                ctx.EndDraw();
            }
            ctx.Target = null;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[doccamshow] 渲染失败: {ex.Message}");
            try { ctx.Target = null; } catch { /* 有意忽略：出图失败只影响这张图 */ }
            return false;
        }

        byte[] bgra = ReadPixels(target, cpu, w, h);
        if (bgra == null || bgra.Length == 0) return false;

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".");
        if (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            var png = PngWriter.EncodeBgraPremultiplied(bgra, w, h);
            File.WriteAllBytes(path, png);
        }
        else
        {
            SaveBgraAsBmp(path, bgra, w, h);
        }
        Console.WriteLine($"[doccamshow] 已写出 {path} ({w}×{h})");
        return true;
    }

    /// <summary>按画面区域实际宽高造一路假画面，塞进展台。</summary>
    private void SetLiveFake(int w, int h)
    {
        int fw = (int)(w * 0.98f);
        int fh = (int)(h * 0.98f);
        DocCam.SetFakeLiveForTest(MakeFakePhoto(fw, fh), fw, fh);
    }
    /// <summary>造一张"模拟原稿"的画面：浅色纸 + 几条深色横线 + 一个彩色块，方便看排版。</summary>
    private static byte[] MakeFakePhoto(int w, int h)
    {
        var buf = new byte[w * h * 4];
        // 纸底（接近白，带一点点米色）
        for (int y = 0; y < h; y++)
        {
            int row = y * w * 4;
            // 顶部略暗，做出"拍摄角度"的层次
            int shade = 236 - Math.Min(18, y * 18 / Math.Max(1, h));
            for (int x = 0; x < w; x++)
            {
                int i = row + x * 4;
                buf[i] = (byte)Math.Clamp(shade - 4, 0, 255);      // B
                buf[i + 1] = (byte)Math.Clamp(shade - 2, 0, 255);  // G
                buf[i + 2] = (byte)Math.Clamp(shade, 0, 255);      // R
                buf[i + 3] = 255;
            }
        }

        // 几道"题目文字"的横线
        int marginX = w / 10;
        for (int line = 0; line < 9; line++)
        {
            int ly = (int)(h * (0.16f + line * 0.075f));
            int lw = (int)(w * (line % 3 == 2 ? 0.42f : 0.62f));
            int thick = Math.Max(2, h / 260);
            for (int y = ly; y < Math.Min(h, ly + thick); y++)
            {
                int row = y * w * 4;
                for (int x = marginX; x < Math.Min(w, marginX + lw); x++)
                {
                    int i = row + x * 4;
                    buf[i] = 90; buf[i + 1] = 90; buf[i + 2] = 92;
                }
            }
        }

        // 一个彩色块（用来验证滤镜/旋转是否看得出变化）
        int bx = (int)(w * 0.66f), by = (int)(h * 0.30f);
        int bw = (int)(w * 0.18f), bh = (int)(h * 0.22f);
        for (int y = by; y < Math.Min(h, by + bh); y++)
        {
            int row = y * w * 4;
            for (int x = bx; x < Math.Min(w, bx + bw); x++)
            {
                int i = row + x * 4;
                buf[i] = 70; buf[i + 1] = 90; buf[i + 2] = 210;   // 偏红
            }
        }
        return buf;
    }

    /// <summary>造若干张快拍，供"相册抽屉"出图。</summary>
    private void AddFakeSnapshots(int count, int w, int h)
    {
        int tw = w / 3, th = h / 3;
        for (int i = 0; i < count; i++)
        {
            // 和真实拍照同一条路径：新照片 Insert(0)（列表是"新在前"）
            DocCam.Snapshots.Insert(0, new DocCamSnapshot
            {
                Id = i + 1,
                Title = $"快拍 #{i + 1}",
                CapturedAt = DateTime.Now.AddMinutes(-(count - i)),
                Width = tw,
                Height = th,
                Bgra = MakeFakePhoto(tw, th),
            });
        }
    }
}
