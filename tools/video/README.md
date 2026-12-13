# 录屏 / 视频验收工具

2026-12-12 落地。用于两件事：

1. **功能验收与演示**：录真实屏幕交互，拆帧/拼图看动作，不再只靠静态截图。
2. **视觉延迟研究**：用高帧率录屏量「屏幕上的笔尖光标 → 墨迹头部」的视觉差。

## 1. 录屏

```powershell
# 先起 InkTeach（或 WPS / PPT）
Start-Process "dist\InkTeach-10.3.0-win-x64\InkTeach.exe"
# 录 5 秒，120fps，带鼠标
powershell -NoProfile -ExecutionPolicy Bypass -File tools/video/record_screen.ps1 `
    -Out reports/_video/clip.mp4 -Seconds 5 -Fps 120
```

- 底层是 FFmpeg 的 `ddagrab`（Desktop Duplication）。
- **不是 gdigrab**：GDI 拍不到 DirectComposition 覆盖层；`ddagrab` 能拍到 DWM 合成后的工具条、卡片、墨迹和 WPS/PPT 放映。
- 录完用 `ffmpeg -ss <秒> -i clip.mp4 -frames:v 1 frame.png` 抽帧。

## 2. 拆帧 / 压缩成片

```powershell
# 抽第 1.5 秒一帧
ffmpeg -y -ss 1.5 -i reports/_video/clip.mp4 -frames:v 1 reports/_video/frame.png

# 每 0.1 秒抽一帧，拼 4×3 contact sheet（需要 ffmpeg 的 tile 滤镜）
ffmpeg -y -i reports/_video/clip.mp4 -vf "fps=10,scale=480:-1,tile=4x3" -frames:v 1 reports/_video/sheet.png
```

## 3. 视频法测「视觉书写延迟」（原型）

```powershell
python tools/video/measure_ink_lag.py reports/_video/lag-140hz.mp4 --speed 986 --start 0.8 --end 1.6
# 60Hz 屏幕：按帧报告（1 帧 = 16.7ms）
python tools/video/measure_ink_lag.py reports/_video/lag-140hz.mp4 --speed 986 --refresh 60
```

原理：恒定速度画水平线，稳态下同一帧里「笔尖光标尖 x」与「墨迹头 x」有固定差；
`延迟 ≈ 差(px) / 速度(px/s)`。脚本用红色墨迹 + 笔尖图标的深色描边定位两者。

**60Hz 用户怎么用**：

- 60Hz 屏幕一帧 **16.7ms**：录制/分析只能分辨「落后 1 帧 / 2 帧」，
  分辨不出 4ms 还是 10ms（它们可能落在同一刷新帧里）。
- 所以对 60Hz 教室机器，**别用录屏证明毫秒数**；用 `--refresh 60` 看
  `median_frames_behind`。目标不是“4ms”，而是**稳定在 1 帧内、没有掉帧/多缓冲**。
- 精确毫秒仍看 `--penlive` / Present 时标；60Hz 端到端还要再加
  0–16.7ms 的刷新等待和面板响应。

**重要限制**（2026-12-12 实测）：

- 这量的是**屏幕上的视觉差**，包含笔画平滑/抽点，不等于 `--penlive` 的
  「输入采样 → Present」。`--penlive` 仍是精确口径（811 样本，中位 4.29ms）。
- 合成鼠标会被 Windows 合并（实测 140Hz 注入只到 ~69Hz），点距变大，
  墨迹头会明显落后；换真实笔或把点距降到 2–3px 才有比较意义。
- 真正端到端（笔尖触屏 → 屏幕出墨）建议用**手机 240fps 慢动作**拍屏幕+笔，
  再按「笔尖接触帧」与「第一帧墨迹」的帧差计算；录屏只能做视觉回归/演示。

## 4. 演示片

```powershell
python tools/video/build_demo.py --out reports/demo-10.3.0.mp4
```

素材默认来自 `reports/_video/` 与 `reports/_video/stills/`；输出 1920×1080 / 30fps / H.264。
