#!/usr/bin/env python3
"""
视频法测「视觉书写延迟」：量同一帧里**笔尖光标**与**墨迹头部**的水平距离。

原理
----
以恒定速度 v 画一条水平线，录 120fps 屏幕视频。稳态下：
    墨迹头部 x < 光标尖 x
    视觉延迟 ≈ (光标尖 x - 墨迹头 x) / v
它量的是**屏幕上的视觉差**（含笔画平滑/预测、合成、录制），
不是 `--penlive` 的「输入采样 → Present」；两者不是同一个口径。

用法
----
python tools/video/measure_ink_lag.py lag.mp4 --speed 986 --start 0.8 --end 1.6

输出：中位 / 均值 / P90（毫秒）、样本数、标注帧 lag-marked.png。
"""
import argparse
import json
import os
import statistics

import cv2
import numpy as np


def detect(frame, y0, y1, min_gap=4):
    band = frame[y0:y1]
    # 红色墨迹（白板上红笔；BGR）
    b, g, r = cv2.split(band)
    red = (r > 150) & (g < 110) & (b < 110)
    xs = np.where(red)[1]
    if len(xs) < 30:
        return None
    ink_x = int(xs.max())
    # 光标：墨迹右侧的深色小图标（自绘笔尖/箭头都有深色描边）
    gray = cv2.cvtColor(band, cv2.COLOR_BGR2GRAY)
    dark = (gray < 100).astype(np.uint8)
    # 只在墨迹右侧找；排除最右边 8px 边框
    dark[:, : min(band.shape[1], ink_x + min_gap)] = 0
    n, labels, stats, _ = cv2.connectedComponentsWithStats(dark, 8)
    best = None
    for i in range(1, n):
        x, y, w, h, area = stats[i]
        if area < 8 or w > 80 or h > 80:
            continue
        # 笔尖在图标左下：取该连通块最左列
        if best is None or x < best[0]:
            best = (x, y, w, h, area)
    if best is None:
        return None
    cursor_x = int(best[0])
    gap = cursor_x - ink_x
    if gap <= 0 or gap > 300:
        return None
    return ink_x, cursor_x, gap


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("video")
    ap.add_argument("--speed", type=float, required=True, help="画线速度 px/s")
    ap.add_argument("--refresh", type=float, default=60.0,
                    help="被测屏幕刷新率（60/120/144/240）；用于把 ms 换成'落后几帧'")
    ap.add_argument("--start", type=float, default=0.8)
    ap.add_argument("--end", type=float, default=1.6)
    ap.add_argument("--y0", type=int, default=600)
    ap.add_argument("--y1", type=int, default=800)
    ap.add_argument("--out", default=None)
    args = ap.parse_args()

    cap = cv2.VideoCapture(args.video)
    fps = cap.get(cv2.CAP_PROP_FPS) or 120.0
    samples = []
    marked = None
    while True:
        ok, frame = cap.read()
        if not ok:
            break
        t = cap.get(cv2.CAP_PROP_POS_MSEC) / 1000.0
        if t < args.start or t > args.end:
            continue
        hit = detect(frame, args.y0, args.y1)
        if not hit:
            continue
        ink_x, cursor_x, gap = hit
        ms = gap / args.speed * 1000.0
        samples.append(ms)
        if marked is None:
            marked = frame.copy()
            cv2.line(marked, (ink_x, args.y0 + 50), (ink_x, args.y1 - 50), (0, 255, 0), 3)
            cv2.line(marked, (cursor_x, args.y0 + 50), (cursor_x, args.y1 - 50), (255, 0, 0), 3)
            cv2.putText(marked, f"gap={gap}px  {ms:.1f}ms", (ink_x, args.y0 - 12),
                        cv2.FONT_HERSHEY_SIMPLEX, 0.9, (0, 0, 0), 2, cv2.LINE_AA)
    cap.release()

    if not samples:
        print("NO_SAMPLES")
        return 2
    samples.sort()
    n = len(samples)
    p90 = samples[min(n - 1, int(round(0.9 * (n - 1))))]
    frame_ms = 1000.0 / args.refresh if args.refresh > 0 else 0.0
    med = statistics.median(samples)
    out = {
        "video": os.path.abspath(args.video),
        "screen_refresh_hz": args.refresh,
        "fps": fps,
        "speed_px_s": args.speed,
        "samples": n,
        "median_ms": round(med, 2),
        "mean_ms": round(statistics.mean(samples), 2),
        "p90_ms": round(p90, 2),
        "min_ms": round(samples[0], 2),
        "max_ms": round(samples[-1], 2),
        # 60Hz 屏幕一帧 16.7ms：低于 1 帧的差异在录屏里是量化噪声，不能当精确 ms。
        "refresh_ms": round(frame_ms, 2),
        "median_frames_behind": round(med / frame_ms, 2) if frame_ms > 0 else None,
    }
    print(json.dumps(out, ensure_ascii=False, indent=2))
    if marked is not None:
        dst = args.out or os.path.join(os.path.dirname(os.path.abspath(args.video)), "lag-marked.png")
        cv2.imwrite(dst, marked)
        print("marked:", dst)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
