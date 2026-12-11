#!/usr/bin/env python3
"""
InkTeach 10.3.0 功能演示片（无声，30fps，1920x1080）。

用法：
  python tools/video/build_demo.py --out reports/demo-10.3.0.mp4

素材默认在 reports/_video/ 下（由录制/出图脚本生成）。
输出用 ffmpeg 管道编码（libx264, crf 20, yuv420p, faststart）。
"""
import argparse
import math
import os
import subprocess
import sys

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
VID = os.path.join(ROOT, "reports", "_video")
STILLS = os.path.join(VID, "stills")
W, H, FPS = 1920, 1080, 30
FONT_R = r"C:\Windows\Fonts\msyh.ttc"
FONT_B = r"C:\Windows\Fonts\msyhbd.ttc"

C_BG0 = (9, 14, 26)
C_BG1 = (24, 35, 56)
C_ACCENT = (64, 156, 255)
C_ACCENT2 = (255, 138, 76)
C_TEXT = (238, 244, 255)
C_MUTED = (190, 205, 225)


def font(size, bold=True):
    return ImageFont.truetype(FONT_B if bold else FONT_R, size)


def bg(seed=0):
    im = Image.new("RGB", (W, H), C_BG0)
    d = ImageDraw.Draw(im)
    for y in range(H):
        t = y / (H - 1)
        c = tuple(int(C_BG0[i] * (1 - t) + C_BG1[i] * t) for i in range(3))
        d.line([(0, y), (W, y)], fill=c)
    # 细网格（不透明深色，避免 RGBA 元组在 RGB 画布上被当成白色）
    for x in range(0, W, 64):
        d.line([(x, 0), (x, H)], fill=(30, 42, 64), width=1)
    for y in range(0, H, 64):
        d.line([(0, y), (W, y)], fill=(30, 42, 64), width=1)
    # 光斑
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ld = ImageDraw.Draw(layer)
    ld.ellipse([-300, -260, 900, 700], fill=(64, 156, 255, 34))
    ld.ellipse([W - 700, H - 500, W + 300, H + 300], fill=(255, 138, 76, 26))
    layer = layer.filter(ImageFilter.GaussianBlur(120))
    im = Image.alpha_composite(im.convert("RGBA"), layer).convert("RGB")
    return im


def rounded(im, radius):
    mask = Image.new("L", im.size, 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, im.size[0] - 1, im.size[1] - 1], radius, fill=255)
    out = im.convert("RGBA")
    out.putalpha(mask)
    return out


def paste_card(frame, card_path, box, height=640, x_center=1430, y_center=560, zoom=1.0, shadow=True):
    im = Image.open(card_path).convert("RGB").crop(box)
    # 宽卡片（截屏 2×2）不能只按高度放大，否则会横到标题上。
    scale = min(height / im.height, 740 / im.width) * zoom
    im = im.resize((max(1, int(im.width * scale)), max(1, int(im.height * scale))), Image.LANCZOS)
    im = rounded(im, 18)
    x = int(x_center - im.width / 2)
    y = int(y_center - im.height / 2)
    if shadow:
        sh = Image.new("RGBA", frame.size, (0, 0, 0, 0))
        sd = ImageDraw.Draw(sh)
        sd.rounded_rectangle([x + 10, y + 18, x + im.width + 10, y + im.height + 18],
                             22, fill=(0, 0, 0, 150))
        sh = sh.filter(ImageFilter.GaussianBlur(26))
        frame.alpha_composite(sh)
    frame.alpha_composite(im, (x, y))
    return frame


def text(d, xy, s, size, color=C_TEXT, bold=True, anchor="la"):
    d.text(xy, s, font=font(size, bold), fill=color, anchor=anchor)


def wrap(d, xy, s, size, max_width, color=C_MUTED, line_gap=10, bold=False):
    """按字符宽度换行（中文没有空格，按词换行会留下孤零零的 "8"）。"""
    f = font(size, bold)
    lines, cur = [], ""
    for ch in s:
        test = cur + ch
        if d.textlength(test, font=f) <= max_width or not cur:
            cur = test
        else:
            lines.append(cur)
            cur = ch
    if cur:
        lines.append(cur)
    x, y = xy
    for line in lines:
        d.text((x, y), line, font=f, fill=color)
        y += size + line_gap
    return y


def header(frame, section, accent=C_ACCENT):
    d = ImageDraw.Draw(frame)
    d.rounded_rectangle([70, 56, 270, 108], 14, fill=(34, 48, 72),
                         outline=(78, 108, 150))
    text(d, (90, 66), "InkTeach 10.3.0", 26, C_TEXT, True)
    d.rounded_rectangle([70, 130, 76, 130 + 6], 3, fill=accent)
    text(d, (96, 116), section, 22, accent, True)


def scene_intro():
    frame = bg().convert("RGBA")
    d = ImageDraw.Draw(frame)
    text(d, (110, 300), "InkTeach", 104, C_TEXT, True)
    text(d, (112, 420), "10.3.0", 150, C_ACCENT, True)
    text(d, (116, 610), "属性卡片 · 白板 · 激光 · 截图 · PPT", 40, C_MUTED, False)
    chips = ["激光独立色板", "全屏截图另存为", "手动 WPS 放映", "横线底纹回来了"]
    x = 116
    for i, c in enumerate(chips):
        w = int(d.textlength(c, font=font(24, True))) + 42
        d.rounded_rectangle([x, 720, x + w, 774], 18, fill=(34, 48, 72),
                             outline=(78, 108, 150))
        text(d, (x + 20, 732), c, 23, C_TEXT, True)
        x += w + 16
    text(d, (116, 940), "2026-12-12 · Windows 10/11 · 绿色版", 24, C_MUTED, False)
    return frame


def scene_card(section, title, subtitle, card_file, box, bullets, accent=C_ACCENT, zoom=1.04):
    frame = bg().convert("RGBA")
    header(frame, section, accent)
    d = ImageDraw.Draw(frame)
    text(d, (100, 210), title, 62, C_TEXT, True)
    wrap(d, (104, 300), subtitle, 27, 820, C_MUTED, 12, False)
    y = 430
    for b in bullets:
        d.ellipse([106, y + 10, 118, y + 22], fill=accent)
        y = wrap(d, (136, y), b, 25, 620, C_TEXT, 8, False) + 18
    paste_card(frame, os.path.join(STILLS, card_file), box, height=640, x_center=1430, y_center=560, zoom=zoom)
    return frame


def scene_pen_picker():
    frame = bg().convert("RGBA")
    header(frame, "属性卡片 · 取色板", C_ACCENT)
    d = ImageDraw.Draw(frame)
    text(d, (90, 210), "每个色位都能改", 64, C_TEXT, True)
    wrap(d, (94, 300), "点已选中的色片，打开自己的取色板：色相 / 明暗、常用色、吸管、十六进制。", 27, 620, C_MUTED, 12)
    for i, b in enumerate(["8 组常用色一键切换", "吸管从屏幕取色", "改色只影响这一格"]):
        d.ellipse([96, 470 + i * 56, 108, 482 + i * 56], fill=C_ACCENT)
        text(d, (126, 462 + i * 56), b, 25, C_TEXT, False)
    paste_card(frame, os.path.join(STILLS, "pen-picker.png"), (300, 55, 890, 748),
               height=760, x_center=1430, y_center=560, zoom=1.02)
    return frame


def montage(cards, labels):
    """cards = [(file, crop_box), ...]，只显示卡片本体，不显示整屏白底。"""
    frame = bg().convert("RGBA")
    header(frame, "七种工具，各自一张卡", C_ACCENT)
    d = ImageDraw.Draw(frame)
    text(d, (90, 190), "卡片跟着工具走", 58, C_TEXT, True)
    text(d, (94, 270), "笔 / 荧光笔 / 激光 / 文本 / 橡皮 / 选择 / 截屏", 26, C_MUTED, False)
    for i, ((f, box), lab) in enumerate(zip(cards, labels)):
        col, row = i % 3, i // 3
        x = 150 + col * 560
        y = 370 + row * 320
        im = Image.open(os.path.join(STILLS, f)).convert("RGB").crop(box)
        scale = min(420 / im.width, 240 / im.height)
        im = im.resize((max(1, int(im.width * scale)), max(1, int(im.height * scale))), Image.LANCZOS)
        im = rounded(im, 14)
        # 卡片背后的深色圆角底板
        tw, th = 470, 270
        d.rounded_rectangle([x - 20, y - 20, x - 20 + tw, y - 20 + th], 18,
                            fill=(28, 40, 60), outline=(62, 88, 122))
        cx = x - 20 + (tw - im.width) // 2
        cy = y - 20 + (th - im.height) // 2
        frame.alpha_composite(im, (cx, cy))
        text(d, (x, y + th - 2), lab, 22, C_TEXT, True)
    return frame


def scene_boardbg_then_clip(clip_path):
    # 前 5 秒：白板背景浮层；后 5 秒：横线底纹上写字
    frame = bg().convert("RGBA")
    header(frame, "白板 · 背景", C_ACCENT2)
    d = ImageDraw.Draw(frame)
    text(d, (90, 190), "横线底纹回来了", 62, C_TEXT, True)
    text(d, (94, 280), "空白 / 横线 / 网格 / 点阵 · 6 个板色 · 5 档不透明度 · 5 档间距", 25, C_MUTED, False)
    # boardbg-fly 已经包含菜单 + 二级浮层，不要再单贴 menu（会重复一个菜单）
    fly = Image.open(os.path.join(STILLS, "boardbg-fly.png")).convert("RGB")
    h = 560
    s = h / fly.height
    im2 = fly.resize((int(fly.width * s), int(fly.height * s)), Image.LANCZOS)
    im2 = rounded(im2, 16)
    x, y = 330, 400
    sh = Image.new("RGBA", frame.size, (0, 0, 0, 0))
    ImageDraw.Draw(sh).rounded_rectangle([x + 10, y + 12, x + im2.width + 10, y + im2.height + 12],
                                         20, fill=(0, 0, 0, 130))
    frame.alpha_composite(sh.filter(ImageFilter.GaussianBlur(22)))
    frame.alpha_composite(im2, (x, y))
    text(d, (x + im2.width + 50, 460), "点「白板背景…」", 25, C_TEXT, True)
    text(d, (x + im2.width + 50, 510), "→ 选「横线」", 25, C_TEXT, True)
    text(d, (x + im2.width + 50, 560), "→ 直接写", 25, C_ACCENT2, True)
    text(d, (x + im2.width + 50, 640), "6 个板色 · 5 档透明度 · 5 档间距", 21, C_MUTED, False)
    return frame


def scene_clip(clip_path, section, title, subtitle, start, end, speed=1.0, accent=C_ACCENT,
               crop=None, caption=None):
    cap = cv2.VideoCapture(clip_path)
    fps = cap.get(cv2.CAP_PROP_FPS) or 60
    frames = []
    i = 0
    while True:
        ok, fr = cap.read()
        if not ok:
            break
        t = i / fps
        i += 1
        if t < start or t > end:
            continue
        frames.append(cv2.cvtColor(fr, cv2.COLOR_BGR2RGB))
    cap.release()
    # 源 fps 可能是 85/120；按时间步长抽帧。
    # speed=1 → 30fps 输出；speed=0.5 → 每 1/60 秒取一帧（慢放 2 倍）。
    stride = max(1, int(round(fps / FPS * speed)))
    out_frames = frames[::stride]
    if not out_frames:
        out_frames = [np.zeros((H, W, 3), np.uint8)] * int(FPS * 2)
    return out_frames, section, title, subtitle, accent, crop, caption


def compose_clip_frame(src, section, title, subtitle, accent, crop, caption):
    frame = bg().convert("RGBA")
    header(frame, section, accent)
    d = ImageDraw.Draw(frame)
    text(d, (70, 160), title, 40, C_TEXT, True)
    if subtitle:
        text(d, (72, 212), subtitle, 22, C_MUTED, False)
    # 画面区域
    if crop:
        x0, y0, x1, y1 = crop
        im = Image.fromarray(src[y0:y1, x0:x1])
    else:
        im = Image.fromarray(src)
    # 放到 16:9 区域（留边）
    maxw, maxh = 1760, 640
    s = min(maxw / im.width, maxh / im.height)
    im = im.resize((int(im.width * s), int(im.height * s)), Image.LANCZOS)
    im = rounded(im, 14)
    x = (W - im.width) // 2
    y = 280
    sh = Image.new("RGBA", frame.size, (0, 0, 0, 0))
    ImageDraw.Draw(sh).rounded_rectangle([x + 10, y + 14, x + im.width + 10, y + im.height + 14],
                                         18, fill=(0, 0, 0, 140))
    frame.alpha_composite(sh.filter(ImageFilter.GaussianBlur(22)))
    frame.alpha_composite(im, (x, y))
    if caption:
        d.rounded_rectangle([90, 950, 90 + int(d.textlength(caption, font=font(24, True))) + 40, 1004],
                            16, fill=(0, 0, 0, 120))
        text(d, (110, 962), caption, 24, C_TEXT, True)
    return frame


def scene_outro():
    frame = bg().convert("RGBA")
    d = ImageDraw.Draw(frame)
    text(d, (W // 2, 300), "InkTeach 10.3.0", 86, C_TEXT, True, "ma")
    text(d, (W // 2, 420), "属性卡片 · 白板 · 激光 · 截图 · PPT", 34, C_MUTED, False, "ma")
    d.rounded_rectangle([W // 2 - 430, 540, W // 2 + 430, 620], 18, fill=(34, 48, 72),
                         outline=(78, 108, 150))
    text(d, (W // 2, 558), "github.com/XueRenYi0/InkTeach", 28, C_ACCENT, True, "ma")
    text(d, (W // 2, 660), "gitcode.com/XueRenYI0/InkTeach-Releases", 24, C_MUTED, False, "ma")
    text(d, (W // 2, 900), "谢谢观看", 26, C_MUTED, False, "ma")
    return frame


class Writer:
    def __init__(self, out):
        self.p = subprocess.Popen(
            ["ffmpeg", "-y", "-hide_banner", "-loglevel", "error",
             "-f", "rawvideo", "-pix_fmt", "bgr24", "-s", f"{W}x{H}", "-r", str(FPS), "-i", "-",
             "-c:v", "libx264", "-preset", "medium", "-crf", "20", "-pix_fmt", "yuv420p",
             "-movflags", "+faststart", out],
            stdin=subprocess.PIPE)

    def write(self, im):
        if im.mode != "RGB":
            im = im.convert("RGB")
        self.p.stdin.write(np.asarray(im)[:, :, ::-1].tobytes())

    def hold(self, im, sec):
        for _ in range(int(round(sec * FPS))):
            self.write(im)

    def close(self):
        self.p.stdin.close()
        self.p.wait()


_BG_CACHE = None


def fade(writer, im1, im2, sec=0.5):
    """先淡到背景，再从背景淡入；避免两张版式很不同的画面直接叠成双曝光。"""
    global _BG_CACHE
    if _BG_CACHE is None:
        _BG_CACHE = bg().convert("RGB")
    n = max(2, int(round(sec * FPS)))
    a = im1.convert("RGB")
    b = im2.convert("RGB")
    bgimg = _BG_CACHE
    half = n // 2
    for i in range(half):
        writer.write(Image.blend(a, bgimg, (i + 1) / half))
    for i in range(n - half):
        writer.write(Image.blend(bgimg, b, (i + 1) / (n - half)))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=os.path.join(ROOT, "reports", "demo-10.3.0.mp4"))
    args = ap.parse_args()

    os.makedirs(os.path.dirname(args.out), exist_ok=True)
    wr = Writer(args.out)
    last_composed = None

    intro = scene_intro()
    wr.hold(intro, 4.0)

    pen = scene_card("属性卡片 · 笔", "笔：颜色 / 粗细 / 线型",
                     "点工具格第二下打开；卡片贴着自己的工具格，右侧放不下向左翻。",
                     "pen.png", (310, 61, 668, 449),
                     ["8 色 4×2 + 5 档粗细", "实线 / 虚线 / 点线", "标题栏 4 个笔槽，各自记忆"])
    fade(wr, intro, pen, 0.5)
    wr.hold(pen, 5.0)

    picker = scene_pen_picker()
    fade(wr, pen, picker, 0.5)
    wr.hold(picker, 5.5)

    cards = montage([
        ("highlighter.png", (376, 61, 734, 449)),
        ("laser.png", (442, 61, 800, 377)),
        ("text.png", (508, 61, 866, 377)),
        ("eraser.png", (574, 60, 931, 150)),
        ("select.png", (726, 61, 1083, 233)),
        ("capture.png", (792, 61, 1149, 236)),
    ], ["荧光笔 · 5 档浓度", "激光 · 独立色板", "文本 · 8 色 5 字号",
        "橡皮 · 像素 / 整笔", "选择 · 矩形 / 套索", "截屏 · 2×2 四段"])
    fade(wr, picker, cards, 0.5)
    wr.hold(cards, 5.5)

    laser = scene_card("属性卡片 · 激光", "激光也有自己的调色板",
                       "8 个色位独立保存；点已选中的色片，打开激光取色板。改激光不会动笔色。",
                       "laser.png", (442, 61, 800, 377),
                       ["8 色 + 5 档粗细", "再点已选色片 = 取色板", "颜色记住，重启恢复"],
                       accent=C_ACCENT2)
    fade(wr, cards, laser, 0.5)
    wr.hold(laser, 5.0)

    board = scene_boardbg_then_clip(os.path.join(VID, "draw-test2.mp4"))
    fade(wr, laser, board, 0.5)
    wr.hold(board, 4.5)

    # 横线底纹上的真实书写（慢放 0.5x）
    clip_frames, sec, title, sub, accent, crop, cap = scene_clip(
        os.path.join(VID, "draw-test2.mp4"), "白板 · 横线", "横线底纹 + 板书",
        "120fps 录制，0.5× 慢放", 0.5, 2.0, speed=0.5, accent=C_ACCENT2)
    for i, fr in enumerate(clip_frames):
        last_composed = compose_clip_frame(fr, sec, title, sub, accent, crop, cap)
        wr.write(last_composed)

    capture = scene_card("属性卡片 · 截屏", "截图：2×2 四段",
                         "全屏 / 隐窗全屏点一下就直接抓图并弹「另存为」，默认目录和格式记住上一次。",
                         "capture.png", (792, 61, 1149, 236),
                         ["截图 / 隐窗截图", "全屏 / 隐窗全屏", "调整阶段也有「保存…」"],
                         accent=C_ACCENT)
    fade(wr, board, capture, 0.5)
    wr.hold(capture, 5.5)

    save_scene = scene_card(
        "截屏 · 全屏保存", "全屏截图：点一下，直接另存为",
        "点「全屏 / 隐窗全屏」当帧抓图；保存框默认上次目录 + 格式。",
        "capture.png", (792, 61, 1149, 236),
        ["全屏 / 隐窗全屏：当帧抓图", "保存框记住上次目录 + 格式", "取消 = 退出，不留在取景态"],
        accent=C_ACCENT)
    fade(wr, capture, save_scene, 0.5)
    wr.hold(save_scene, 5.5)

    ppt_frames, sec, title, sub, accent, crop, cap = scene_clip(
        os.path.join(VID, "ppt-clip.mp4"), "PPT 放映", "手动 WPS 放映也进得去",
        "关掉放映后 WPS 编辑窗还在，翻页条也会立即退出", 0.8, 3.8, speed=1.0,
        accent=C_ACCENT)
    for i, fr in enumerate(ppt_frames):
        last_composed = compose_clip_frame(fr, sec, title, sub, accent, crop,
                                           "WPS 12 · 手动 F5 · 第 1/43 页")
        wr.write(last_composed)

    lag_frames, sec, title, sub, accent, crop, cap = scene_clip(
        os.path.join(VID, "draw-test2.mp4"), "书写 · 慢放", "120fps 录屏看书写",
        "0.25× 慢放；视觉上的笔尖→墨迹包含笔画平滑，精确口径仍是 --penlive", 0.45, 1.10,
        speed=0.25, accent=C_ACCENT2)
    for i, fr in enumerate(lag_frames):
        last_composed = compose_clip_frame(fr, sec, title, sub, accent, crop, cap)
        wr.write(last_composed)

    # 数据结语
    stat = bg().convert("RGBA")
    header(stat, "实测数据", C_ACCENT)
    d = ImageDraw.Draw(stat)
    text(d, (W // 2, 300), "真笔书写延迟", 44, C_MUTED, False, "ma")
    text(d, (W // 2, 370), "4.29 ms", 130, C_ACCENT, True, "ma")
    text(d, (W // 2, 530), "中位 · 811 样本 · P99 8.66 ms", 32, C_TEXT, False, "ma")
    text(d, (W // 2, 640), "性能门禁 0.95ms / 1.36× · 上屏 15.01ms / 1.80 帧", 26, C_MUTED, False, "ma")
    text(d, (W // 2, 740), "录屏法只做视觉验证与演示，不替代硬件时标的 --penlive", 24, C_MUTED, False, "ma")
    fade(wr, last_composed if last_composed is not None else bf, stat, 0.5)
    wr.hold(stat, 5.0)

    outro = scene_outro()
    fade(wr, stat, outro, 0.6)
    wr.hold(outro, 4.0)

    wr.close()
    print("wrote", args.out)


if __name__ == "__main__":
    main()
