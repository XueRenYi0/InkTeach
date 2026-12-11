# 录屏验收 / 视频法延迟研究（2026-12-12）

## 结论先说

1. **录屏可以做功能验收和演示**：`ddagrab`（Desktop Duplication）能拍到
   DirectComposition 覆盖层、工具条、卡片、墨迹和鼠标指针；GDI 的 `gdigrab` 不行。
2. **录屏不能替代 `--penlive` 做精确书写延迟**：
   - 录屏量的是「屏幕上的笔尖光标 → 墨迹头部」的**视觉差**，包含笔画平滑/抽点；
   - 合成鼠标会被 Windows 合并（140Hz 注入实测只到 ~69Hz），点距变大，
     墨迹头会明显落后，数字被放大；
   - 真正端到端（笔尖触屏 → 出墨）应使用**手机 240fps 慢动作**拍屏幕+笔，
     再用「笔尖接触帧 → 第一帧墨迹」的帧差计算。
3. 本版交付了：
   - `tools/video/record_screen.ps1`：一条命令录屏（带光标）；
   - `tools/video/measure_ink_lag.py`：视频法测视觉延迟的原型；
   - `tools/video/build_demo.py`：10.3.0 演示片合成；
   - `reports/demo-10.3.0.mp4`：63 秒功能演示（无声，1920×1080 / 30fps）。

## 1. 录屏链路

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/video/record_screen.ps1 `
    -Out reports/_video/clip.mp4 -Seconds 5 -Fps 120
```

FFmpeg 命令核心：

```
-f lavfi -i "ddagrab=framerate=120:draw_mouse=1"
-t 5 -vf "hwdownload,format=bgra"
-c:v libx264 -preset ultrafast -crf 18 -pix_fmt yuv420p
```

实测（2026-12-12，本机 2560×1440 @120Hz）：

| 检查 | 结果 |
| --- | --- |
| 工具条 / 卡片 / 白板 / 墨迹 | 能拍到 |
| 鼠标指针 | 能拍到（`draw_mouse=1`） |
| WPS 放映窗 + PPT 条 | 能拍到 |
| 直接用 `gdigrab` | 拍不到覆盖层（已排除） |

## 2. 视频法视觉延迟：原型与结果

### 方法

用 `--board --syscursor` 起白板，以恒定速度画一条水平线，120fps 录屏。
稳态下同一帧里：

```
视觉延迟 ≈ (笔尖光标尖 x - 墨迹头 x) / 画线速度
```

`tools/video/measure_ink_lag.py` 用红色墨迹 + 笔尖图标的深色描边定位两者，
逐帧统计中位/均值/P90。

### 实测与限制

原型跑通并输出了样本（约 54 帧，gap 随帧稳定），但**这个数字不能当产品延迟**：

- 脚本注入 7px/7.1ms（名义 140Hz），Windows 实际只合并到 **69Hz**、点距 ~10px；
- 墨迹头为了平滑会落后若干个输入点，gap 被放大到几十像素；
- 真正 `--penlive`（输入采样 → Present）仍是 **4.29ms 中位 / 8.66ms P99（811 样本）**。

所以：**录屏用于“视觉回归 / 演示 / 发现明显卡顿”，精确延迟仍以 `--penlive` 为准；
端到端人眼延迟建议手机 240fps。**

## 2.1 60Hz 屏幕（教室机器常见）的特别说明

60Hz 屏幕一帧 **16.7ms**，这决定了录屏法的分辨上限：

- 4ms、10ms、16ms 的差异可能落在**同一刷新帧**里，录屏分不出来；
- 有意义的口径不是“毫秒”，而是 **落后几帧**（0 / 1 / 2 帧）和**有没有掉帧**；
- 如果目标是“60Hz 上跟手”，应保证稳定 **≤1 帧**，而不是拿录屏去证明 4ms；
- 精确毫秒仍用 `--penlive` 的「输入采样 → Present」；60Hz 的端到端
  ≈ 这段 + 0–16.7ms 刷新等待 + 面板响应。

`measure_ink_lag.py --refresh 60` 会输出 `refresh_ms` 和 `median_frames_behind`，
就是给这个口径用的。

### 手机 240fps 的建议流程

1. 手机固定，画面同时包含**笔尖**和**屏幕落墨点**；
2. 慢动作 240fps 录 3–5 秒，写 5–10 笔；
3. 逐帧找「笔尖接触屏幕」帧和「第一帧出现墨迹」帧；
4. `延迟 = (出墨帧 - 接触帧) / 240 * 1000 ms`；
5. 至少 30 笔取中位数；和 `--penlive` 对比，差值就是显示/合成/摄像头那一段。

## 3. 演示片

`reports/demo-10.3.0.mp4`（63 秒，1920×1080，30fps，H.264，无声）：

- 属性卡片：笔 / 荧光笔 / 激光 / 文本 / 橡皮 / 选择 / 截屏；
- 每个色位都能改色 + 激光独立色板；
- 白板 4 档底纹（横线选中）+ 横线底纹上的真实板书；
- 全屏截图 / 隐窗全屏：点一下直接另存为；
- 手动 WPS 12 放映进入 / 退出；
- 120fps 录屏慢放 + 真笔 4.29ms 数据。

合成脚本：`tools/video/build_demo.py`；素材在 `reports/_video/`（未进 git）。
