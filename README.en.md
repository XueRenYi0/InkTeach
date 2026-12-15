# InkTeach · Annotation overlay for the Windows classroom

[中文](README.md) | [English](README.en.md) | [日本語](README.ja.md) | [한국어](README.ko.md) | [Deutsch](README.de.md) | [Français](README.fr.md) | [Español](README.es.md) | [Português (Brasil)](README.pt-BR.md) | [Русский](README.ru.md) | [Italiano](README.it.md)

**A transparent overlay that lets you write on top of PowerPoint, WPS, or literally any app.**
Not "one more whiteboard" — a board layer *pasted over* someone else's software. Your ink lives
on its own layer, the slide underneath is untouched, and one click hands the mouse back.

[![Release](https://img.shields.io/github/v/release/XueRenYi0/InkTeach?label=release&color=blue)](https://github.com/XueRenYi0/InkTeach/releases/latest)
[![License](https://img.shields.io/badge/license-GPLv3-blue)](LICENSE)
![Platform](https://img.shields.io/badge/platform-Windows%2010%20%2F%2011%20x64-lightgrey)
[![Downloads](https://img.shields.io/github/downloads/XueRenYi0/InkTeach/total)](https://github.com/XueRenYi0/InkTeach/releases)

**Download**: [GitHub Releases](https://github.com/XueRenYi0/InkTeach/releases/latest) (`InkTeach-Setup-<ver>.exe`, or the portable `InkTeach-<ver>-win-x64.zip`)
｜[GitCode mirror (China)](https://gitcode.com/XueRenYI0/InkTeach-Releases/releases)
｜**Website**: <https://www.inkteach.com/>

> **Latest 9.9.9 (2026-11-25)**: heavy-duty performance work for **long, annotation-packed lessons** (leaner idle
> memory, frame-budgeted repaints, per-window multi-monitor skipping, and taper-preserving stroke thinning) — no
> stutter and no lost pen taper under load. **Shape area-erasing is now v36: zero deformation, precise melting**,
> so erased shapes keep their exact geometry. Drawing new shapes now **snaps to existing vertices / centers /
> midpoints / origins**, multi-stroke solids show a step-by-step hint (Esc cancels), and **Shift** draws a perfect
> square / circle.
>
> *This English README is a summary. The Chinese [README.md](README.md) is the authoritative, most
> current version.*

**Requirements**: Windows 10 / 11 x64, **no .NET install needed** (self-contained).
PowerPoint/WPS integration requires PowerPoint or WPS installed; everything else works without.

<p align="center"><img src="design/readme/00-演示.gif" width="800" alt="Demo: draw a rough circle, hold still, it snaps into a real circle; select and drag it; then screenshot mode"></p>

---

## Quick start

1. Download `InkTeach-Setup-9.9.0.exe`, double-click, Next, Done — or unzip the portable build.
2. Open PowerPoint/WPS in slideshow mode, or any app; the InkTeach toolbar sits at the bottom.
3. Write with a pen or mouse. `Ctrl+L` = laser, `Ctrl+E` = eraser, `Ctrl+Alt+Shift+T` hands the mouse back; press it again to return to the pen (9.3.2).
4. Hold `Ctrl+Alt+Shift+Q` and flick to a sector to switch tools without hunting for the toolbar.

## Made for maths: function graphs + solid geometry

Not just “it can draw shapes”: **every defining element is draggable** — change a parabola's opening,
inspect a hyperbola's asymptotes, resize a cylinder, with live angle / radius / length readouts.

- **Function graphs**: parabolas in four directions, hyperbolas (with optional asymptotes), sine /
  cosine / tangent / wave, coordinate systems.
- **Conic sections**: hyperbola with / without asymptotes, ellipse with / without foci, side by side.
- **Solid geometry**: cylinder / cone / frustum / sphere, prism / pyramid / truncated pyramid;
  base, apex and generatrix are all draggable.

<p align="center"><img src="design/readme/20-函数图像.png" width="900" alt="Function graphs: four parabola directions, hyperbolas, sine and cosine"></p>

<p align="center"><img src="design/readme/21-圆锥曲线.png" width="900" alt="Hyperbola with/without asymptotes, ellipse with/without foci"></p>

<p align="center"><img src="design/readme/22-立体几何.png" width="900" alt="Cylinder, cone, frustum, sphere, prisms and pyramids"></p>

## What makes it different

### ① The settings rail is a 6-pixel line until you need it

Above the selected tool there is a **settings rail that is never left open** — it is collapsed to a
**6-pixel** strip. Hovering expands it to the full **34-pixel** rail in 120ms; leaving, it waits
**450ms** before collapsing. That "fast in, slow out" timing is the same one Windows uses for
taskbar auto-hide.

**And it stays clickable while collapsed**: all 12 swatches remain directly clickable in that
6-pixel strip, because picking a colour is the highest-frequency action and forcing a two-step
interaction is the same as saying it's not good enough.

<p align="center"><img src="design/readme/01-主工具带.png" width="880" alt="Toolbar: the settings rail expanded above the capsule bar"></p>

<p align="center"><img src="design/readme/14-色带收起.png" width="880" alt="Rail collapsed: day-to-day it is just a 6-pixel colour line"></p>

### ② Dock it away and only a 48-pixel handle is left

Drag the bar to the bottom edge and it shrinks to a **handle** — 48 long, 8 thick, tinted with your
current ink colour. 48 is not arbitrary: the project's own rule says "48 is the smallest thing you
can reliably hit, which is enough for touchscreens" — and *hiding it is exactly the moment you most
need one clean hit*, because a classroom often has no keyboard at all.

Docking triggers only when you are within **10 px of the screen bottom** (not of the taskbar), so the
default position never hides by accident. Hiding has to be a deliberate drag.

<p align="center"><img src="design/readme/15-贴边隐藏.png" width="300" alt="Dock-away: shown as a round knob (left), hidden at the bottom edge it becomes a 48×8 handle (right)"></p>

### ③ The radial palette — hold a global key, flick, release

`Ctrl+Alt+Shift+Q` (**a global key: it works while any other app is in front**): hold it and eight
sectors appear at the cursor; flick toward the function you want and **release to apply**.
Eight sectors (clockwise from north) = common colour / highlighter / next colour / select / eraser /
clear page / previous colour / undo. The centre shows the current tool icon + colour ring and
previews the sector under the cursor.

- **Common colour is fixed at north**, and its colour follows the main colour band (red by default;
  change that swatch and the sector follows). The east/west cells are next/previous colour — the
  neighbours of the current colour in the main band, read from the same live band.
- **Clear page is at the south-west corner** (trash icon); **one click** runs it (current page only, reverts with one Ctrl+Z);
  **undo is at the north-west corner**.
- The palette **no longer closes after 5s** (9.4.0): it stays until release / click / click outside / Esc.
- Skipping the wait: the palette appears after 120ms, so an expert can flick before it is ever shown.
- **It also works while pass-through is on** — it is the way to *take the pen back* from the app
  underneath: picking a sector exits pass-through and switches to it. Release at the dead centre to
  just cancel and stay passed through.
- It adds no new commands at all: every sector runs the exact same code path as the tool keys.

<p align="center"><img src="design/readme/17-呼出盘-深色.png" width="300" alt="Radial palette: hold the global key and eight sectors appear at the cursor (dark theme)"></p>

### ④ Pass-through, and global keys to come back

Click the "mouse" cell (or press `Ctrl+Alt+Shift+T`) and the mouse goes to the app underneath, so
you can click your slide normally. When you want to write again you don't have to hunt for the bar —
global keys pull you back: the palette to switch tools, the same key to leave pass-through, and one
to quit. **Leaving pass-through directly returns to the pen** (9.3.2); clicking another tool cell
while passed through still switches to that tool. All three global keys are `Ctrl+Alt+Shift+…` — three modifiers — precisely so they don't
collide with other software.

### ⑤ A rough shape becomes a real one when you pause

Draw a wonky circle, pause about 400ms, and it snaps into a **proper** circle; keep holding and you
can still drag it into place before releasing. Same for lines, rectangles, triangles and
parallelograms. Snapping is the same machinery as "draw a line with the line tool" (soft snap ±1°
at special angles, `Shift` for a 15° grid, `Alt` for free).

### ⑥ 22 shapes, including the ones maths teachers actually need

Line / arrow / rectangle / ellipse / circle / triangle / parallelogram / coordinate system;
parabola / hyperbola / sine / cosine / wave / tangent; cylinder / cone / frustum / sphere /
prism / pyramid / truncated pyramid.

**Every defining element is a draggable handle** (endpoints, semi-axes, vertex, foci, asymptotes…),
with shape snapping while dragging (square, circle, orientation) and live angle / radius / length
readouts.

<p align="center"><img src="design/readme/08-图形上带.png" width="880" alt="Shape rail: 22 entries, conics and solids included"></p>

<p align="center"><img src="design/readme/18-图形库.png" width="720" alt="Shape library overview: 22 categories, each with several variants (solid / dashed / dotted, grid / no grid…)"></p>

<p align="center"><img src="design/readme/19-学科图形.png" width="880" alt="Subject shapes: parabolas in four orientations, hyperbolas, sine / cosine / wave, tangent, plus cylinder / cone / frustum / sphere"></p>

### ⑦ Per-slide isolation in PowerPoint

Slideshow mode enters and leaves automatically. **Ink on each slide is fully isolated**; you can
still scroll within a slide and each slide remembers where you were. Slides are saved and restored
automatically, and **this slide's ink can be replayed**. If PowerPoint/WPS isn't there, you get
*zero symptoms* — just no linkage, no errors, no dialogs.

### ⑧ A dark theme that was re-tuned, not inverted

The dark theme covers the toolbar, floating panels, tooltips, the PowerPoint strip and the classroom
windows. The two themes were graded **separately**: the light one reads thickness from a dark bottom
edge, the dark one from a light top sheen. Simply inverting the light values collapses the sense of
depth.

<p align="center"><img src="design/readme/16-色带展开-深色.gif" width="880" alt="Animation: in the dark theme the rail goes from a thin line to the full settings rail"></p>

<p align="center"><img src="design/readme/05-深色主题.png" width="880" alt="Dark theme toolbar"></p>

<p align="center">
<img src="design/readme/13-更多面板-深色.png" width="600" alt="Dark theme: the More panel">
&nbsp;&nbsp;
<img src="design/readme/11-课堂窗-深色-计时.png" width="600" alt="Dark theme: timer window">
</p>

---

## The interface

### One toolbar that folds away

A capsule toolbar pinned to the bottom of the screen; **the rail above it grows for the current
tool** — pen = swatches + line style + width, shapes = 22 entries, eraser = size,
whiteboard = board colour + pattern, capture = two capture modes.

The bar can be dragged anywhere and docks to the bottom edge; two density modes
(**minimal** keeps `[mouse][board][pen][eraser][undo][more]`, and both modes keep the same order);
right-click cancels or restores pinning; hovering about 0.5s (long-press 0.6s on touch) pops up
"name + shortcut + description".

### Writing

- **Pressure** follows the WPF / Windows Ink convention:
  `width = preset × clamp(2.0 × pressure, 0.10, 2.0)` (half pressure = 1.0×, full = 2.0×), rendered
  with Direct2D's native ink `ID2D1Ink` (per-point radius). Mouse and pressure-less devices fall back
  to a constant width.
- **Responsiveness**: each frame waits for "the previous frame is already on screen" before pumping
  messages and submitting, which takes *Present returned → pixels changed* from 3.5 refresh periods
  down to **1.0**. On a real pen the ink is composited by the system (wet ink), and a low-latency GC
  mode is enabled while writing — a self-test asserts no second-generation collection during a stroke.
- **Two erasers**: whole-stroke (delete whichever stroke you touch) and area (erase only what you
  touch, splitting the stroke in two). The area eraser's size follows hand speed (no shrink when
  slow, capped at 2.5× on a fast sweep), and the box you see *is* the affected region.

### Touch modes (9.3.2)

- **Settings → Writing → Touch mode**, two options:
  - **Gestures (default)**: one-finger writing; two-finger vertical scroll / horizontal page turn;
    two-finger tap or hold opens the radial palette; three-finger erase; one-finger hold selects.
  - **Single-finger**: only one contact writes; **no gestures at all** (no hold-to-select, no palette,
    no three-finger erase). The toolbar eraser still works.
- **Palm erase**: a palm or the back of your hand landing on the canvas enters the same shared erase
  session as three-finger erase (same eraser, size and cursor feedback). The palm only starts it —
  1–3 fingers can keep erasing after the palm lifts, and the session ends only when the last contact
  lifts. It does not trigger while the pen is down or within 500 ms of pen-up; single-finger mode does
  not enable palm erase. Multi-writer is not enabled yet.

### Three pens: pen / highlighter / laser (9.2.1)

- Three classroom “voices”: **pen** for derivations, **highlighter** for emphasis, **laser** for
  pointing at what you are explaining.
- Switch with `Ctrl+P / I / L`, or hold `Ctrl+Alt+Shift+Q` and flick to a sector.
- **Laser pointer**: clean red edge + white core, no outer halo; readable on whiteboards, slides and
  dark backgrounds. The full trail stays while writing; after release it holds for **2 seconds**,
  then fades as one piece over **0.6 seconds**. Width is 2–24 logical pixels; it is **not ink**.
- 9.2.1 fixes the occasional red afterimage left after the last trail fades.

### Selecting and editing

Click to select ink (`Shift` add / `Alt` subtract), rectangular marquee (touch selects), or lasso
(a point counts when 80% of its samples are inside). The selection frame has 8 handles plus a rotate
handle, with 90° soft snapping (`Shift` 15° grid, `Alt` free). **Small objects automatically switch
to a minimal frame** so handles never sit on top of the content and the scaling anchor stays on the
object's own corner.

Six-cell action bar: **collapse / colour / duplicate / delete / AI / ⋯**. Pin top/bottom, save,
flip H/V, lock and gallery live in ⋯; low-frequency actions no longer stretch the bar and no
second-level popup is used. Images and shapes use **five cells**: images replace colour with
“save” and hide AI; shapes keep colour and hide AI. The colour panel has
a continuous width slider (live readout while dragging, one undo step on release), three line styles,
a 4×4 palette plus HSV picking. Duplicate (9.2.4) keeps the original, creates a selected 24px-offset
copy (clipboard copy is on the selection band); the old infinite drag-copy mode is gone.
**During drag or rotation the model is not touched at all** — the preview is drawn on the floating
layer and committed on release as a single undo step.

A coloured **AI** cell sits next to the last cell of the action bar (9.6.0): with handwriting selected,
choose “Recognise text” to create a normal text box in place, with the **original ink kept**. Inline
LaTeX formulas, font / line spacing and per-line red/blue are preserved from the OCR result; complex
layouts (multi-column, labels beside diagrams) are rejected instead of being mis-arranged. The text
box can be undone or deleted on its own.

**Object snapping (9.2.0; axis targets 9.2.2; curve seams 9.2.3)**: dragging a single shape or
image aligns the selection frame's left / centre / right with the target's left / centre / right
(and the same horizontally), with a soft 24px intersection gate, 5px enter / 8px exit, and `Alt` to
disable temporarily. Since 9.2.2, axis-like targets (lines, arrows, number lines) expose only their
true centreline, so a sine wave aligns to the X axis instead of catching the stroke's top or bottom
edge. Since 9.2.3, two sine / cosine / wave strokes snap by their curve centreline endpoints when
joined, so the seam no longer keeps a one-stroke-width step. The target frame is never drawn; only
the dragged object gets a pale-orange centre cross. Circles use a fine ink dot as their permanent
centre mark.

<p align="center"><img src="design/readme/03-选中与操作条.png" width="620" alt="Selection frame, action bar and colour panel"></p>

### Capture · export · clipboard

- **Capture**: pressing freezes the whole screen → drag a frame (mask with a hole, guides, size
  readout) → release to adjust (8 handles, arrow-key nudging) → the image **lands in place**, is
  auto-selected and goes to the clipboard. Two modes: "with annotation" and "hide the overlay"
  (captures only what is underneath).
- **Export**: selected objects to transparent PNG / white-background PNG / JPEG / BMP;
  "More → Save image" writes the whole board to a file.
- **Clipboard object channel**: `Ctrl+C` puts **both** the object bytes and a transparent PNG into
  the same clipboard session — paste back into InkTeach and it's still **an editable object**,
  paste into Word / PowerPoint / WeChat and it's an image.

<p align="center"><img src="design/readme/04-截图取景.png" width="520" alt="Capture adjust: 8 handles, size readout, confirm/cancel"></p>

### Whiteboard · classroom tools

- **Whiteboard**: an opaque layer (white / green / black plus grid or ruled patterns); your ink is
  still there when you switch back to the slide.
- **Timer / random student picker**: two independent centred windows that share the toolbar's visual
  language, in both themes. The timer keeps four independent modes (switching tabs doesn't stop a
  running one, it rings at zero); the fourth, **Clock**, just shows local `HH:mm` (24-hour, no
  seconds). It collapses to a **206×48** clock (same height as the PDF bar) and can go truly
  fullscreen; at zero the **digits and the progress ring turn red together**, readable from the back
  of the room.
  The stopwatch always shows total time; **Lap** records a split without stopping it, and pausing
  shows per-lap, cumulative, average, fastest and slowest times. Continue keeps the records;
  Reset clears them. A collapsed clock comes back automatically when a PDF opens, unless you closed
  it with ×; opening the timer manually re-enables that.
  The picker never repeats anyone (and resets when exhausted); the roster lives in
  `%APPDATA%\InkTeach\Names.txt`, and with no roster it can pick student numbers `1–N` directly.

<p align="center">
<img src="design/readme/06-课堂计时器.png" width="600" alt="Timer: ring progress, labelled primary button">
&nbsp;&nbsp;
<img src="design/readme/07-随机点名.png" width="600" alt="Random picker: drawn names as chips">
</p>

<p align="center">
<img src="design/readme/09-计时改时长.png" width="560" alt="Editing the duration: hours/minutes/seconds columns">
&nbsp;&nbsp;
<img src="design/readme/10-计时最小化.png" width="320" alt="Minimised: 206×48 clock">
&nbsp;&nbsp;
<img src="design/readme/12-课堂窗-深色-点名.png" width="560" alt="Random picker, dark theme">
</p>

> The timer's ring **follows your current ink colour** — a red pen gives a red ring, switching to a
> blue pen turns it blue. The single safety valve: if the ink colour is below 3:1 contrast against
> the panel (a white pen on a light panel, say) it falls back to the accent colour, because an
> invisible timer is a bug, not a style.

---

## Why Direct2D and .NET 10

A common question: "isn't Direct2D overkill for an annotation app?"
It isn't. We didn't pick it to draw animations — we picked it because three things **only this path
can do**, and none of them is a visual effect.

### Why Direct2D / DirectComposition

**① The system compositor draws the ink; the CPU only sends points.**
With pressure we use D2D's native ink `ID2D1Ink` (per-point radius). During a real pen stroke the
"wet ink" trail is handed to **Windows' inking engine** (DwmInk trail) — it is not something we
fake. The point isn't "our latency is lower" (anyone can claim latency); it's that **wet ink doesn't
have to be chased**: the OS provides it and our only job is delivering points on time.

**② Three layers, one pipeline, each with incremental dirty-rect updates.**
The board content layer, the overlay UI and the PowerPoint strip are separate composition targets.
The content layer is tiled in canvas space (`CanvasTiles`) and patched by dirty rectangle — a new
stroke repaints only that tile, and **dragging a selection of 10,000 objects repaints 0 content
tiles per frame**: the preview goes to the floating layer and only lands on release.

**③ Every pixel of UI is drawn by us — there is not a third-party control in the app.**
Corners, shadows, hover states, the colour rail, segments, chips: all our own geometry. The payoff
is concrete: **dark theme, 200% DPI and projector colour shifts are all changes to one file**
(`src/InkUi/Tokens.cs`) — no fighting a framework's theming, no living with its behaviour.

**The cost, stated plainly**: with no visual designer, we substitute "single source of truth plus
offscreen rendering" — `--panelshow` renders any cell or panel offscreen as a design proof.

### Rendering-pipeline details (added in this round)

This round adds no features; it re-walks the dirty-rect / camera / tile-cache path against mature
upstreams — **Xournal++'s tiles and preload, Rnote's viewport margin, MyPaint's tile discipline,
Excalidraw's camera handling, Windows Terminal's back-buffer invariant**. Where their stable
approach fits, we align with it instead of reinventing it:

| Detail | What we do |
|---|---|
| **Canvas-space tile cache** | The content layer is baked into **256 px tiles** (origins aligned to canvas pixels, seamless); tiles stay inside a budget and are LRU-evicted beyond it |
| **Dirty rects + partial present** | Each frame submits the minimal set of dirty rectangles (`Present1`); dirty rects of persistent UI such as the scrollbar are **gated by visibility** — an invisible scrollbar contributes nothing, otherwise "scrollbar ∪ ink" would push a neighbouring column off screen |
| **Two-frame back-buffer consistency** | After a camera change (scroll / zoom) the next **two frames repaint the full screen**, so both back buffers hold the new camera — borrowed from Windows Terminal's back-buffer discipline |
| **Off-viewport prefetch** | A ring of tiles outside the viewport is baked during idle frames (rate-limited, budgeted, and can be turned off) — scrolling into a new area never has to "catch up" (Xournal++ preload / Rnote viewport margin) |
| **Camera rounding** | Camera translation is rounded to device pixels, so static content repainted in place cannot smear from sub-pixel jitter |
| **Zero-repaint dragging** | Dragging / rotating a 10,000-object selection repaints **0 content tiles per frame**: the preview lives on the floating layer and lands on release (one undo step) |
| **Order-preserving undo** | Undoing a "clear" **inserts each stroke back at its original index**, so the document is byte-for-byte what it was before the clear |

### Why .NET 10 (instead of C++, WPF or WinUI3)

| Reason | What it actually means |
|---|---|
| **It has to install on school machines** | Self-contained: unzip and run. **No UAC, no .NET install, works from a USB stick** (NativeAOT by default since v8.9.0: ~11MB single exe, <5MB zip). School PCs often lock down installation — if it can't install, it can't be used |
| **No UI framework baggage** | What we need is "a transparent overlay with per-frame incremental redraw". WPF/WinUI composition and theming are pure overhead here (WinUI's Mica/acrylic drops frames on projectors, and we deliberately do no blur) |
| **AOT has landed and is the default** | "Custom-drawn UI + P/Invoke + Vortice" is one of the **few Windows desktop stacks that can go Native AOT** — WPF, WinForms and WinUI3 officially don't support trimming/AOT. Since v8.9.0 we ship AOT by default: cold start 747→642ms, package shrunk from a 74MB folder to an 11.1MB single exe (the JIT self-contained build stays available via `publish.ps1 -Jit`) |
| **We control the GC** | Writing switches to `SustainedLowLatency`, and a self-test asserts **no second-generation collection happens during a whole stroke** — something you only get if you can drive GC modes yourself |

**Known weak spots** (no overclaiming):
- ~~Native AOT~~: **landed and default** since v8.9.0 (the `dynamic` COM in `PptLink` was
  rewritten to raw vtables + IDispatch; Vortice 3.8.3 is itself annotated AOT-compatible).
  The JIT self-contained build stays available via `publish.ps1 -Jit`;
- ~~.NET 10 upgrade~~: **done** (.NET 8 security updates ended 2026-11-10; v8.9.0 ships
  .NET 10, supported to 2028-11);
- **Memory isn't cheap**: 92.6MB committed when idle (88.4MB on the AOT build; ~388MB with
  10,000 strokes) — about 28MB is the .NET runtime plus assemblies (~12MB under AOT), ~42MB
  D3D/D2D devices and swap chains, the rest our own code and data.

### Measured numbers (2× display / Iris Xe; method and environment in the docs below)

| Metric | Number |
|---|---|
| Present returned → pixels changed | **1.0 refresh period** (3.5 without pacing) |
| Dragging a 10,000-object selection | **0 tiles/frame** repainted; mean 2.7ms / max 5.5ms per frame |
| Idle frames | **0** (the UI draws when something moves) |
| Panel / animation frames | ~0.5 – 1.5 ms |
| Cold start (window visible) | **267 ms** (blank WPF window on the same machine: 402 ms) |
| Full re-tile of 10,000 strokes | ~190 ms (stress benchmark) |
| GC during writing | `SustainedLowLatency` held for a whole stroke, asserted no 2nd-gen collection |
| Memory (idle / 10,000 strokes) | 93 MB / 392 MB committed |

> **2026-11-10 re-test note** (2520×1680 / 90Hz / Iris Xe): the table above is the historical
> 2880×1800 baseline and is not directly comparable. Re-test: idle commit ~91 MB; 10k single-screen
> full re-tile ~227–231 ms; 10k scroll worst *work* frame 18–19 ms (root cause: lazy geometry build
> + gen-2 GC, not the tile cache), mean work frame ~5 ms. Full data:
> `reports/性能数据审计-20261110.md` (Chinese).

### Languages

- Installer/app support a **fixed set of 10**: Simplified Chinese / English / Japanese / Korean /
  German / French / Spanish / Brazilian Portuguese / Russian / Italian. No new languages are
  planned; the focus is completing these 10. In the app: **Settings → General → Language**;
  pick from the dropdown, then click **Restart to apply**. CLI override: `--lang en`,
  `--lang ja`, etc.
- The first pass covers the main toolbar, More, Settings, Help and file dialogs.
  All 10 locales now have the same 523-key table; the next step is native review and
  real font/layout validation. RTL (Arabic/Hebrew) and complex scripts are not included.
  Locale files live in `src/InkLocalization/Locales/<code>/` and are split by domain;
  new UI text should go through `Loc`, not into `FullUi.cs` / `Engine.cs`.

---

## Lightweight: Windows 10 / 11, no .NET

- Native AOT single exe, about **11MB**; the 9.4.0 installer is **8.59MB** and the portable zip **9.57MB**.
- **No .NET install, no UAC, no administrator rights**; the portable build is unzip-and-run.
- On 4GB classroom machines, PDF pages are cached only around the viewport and rendered in the
  background, so memory does not grow with the page count.
- Under the hood it is Direct2D drawing plus Native AOT; what you feel is the responsive toolbar,
  smooth ink and a small download.

## Install

1. **Installer (recommended)**: `InkTeach-Setup-<ver>.exe` — double-click, next, done.
   **No UAC**: it installs per-user into `%LOCALAPPDATA%\Programs\InkTeach`, which is what lets
   auto-update replace the app without admin rights. Silent install for fleets:
   ```powershell
   .\InkTeach-Setup-<ver>.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART
   ```
2. **Portable**: unzip `InkTeach-<ver>-win-x64.zip` and run `InkTeach.exe`. Copy only the app
   folder to another machine — don't carry over `%APPDATA%\InkTeach` from your dev box.

**Start with Windows (optional, off by default)**: enable it under **More → Settings → Appearance →
Start with Windows**. It writes only the current user's
`HKCU\Software\Microsoft\Windows\CurrentVersion\Run` entry — no UAC, no admin. At sign-in InkTeach
waits in the background in pass-through mode with the toolbar collapsed to a ball; click the ball or
launch the exe again to start annotating. It does not reopen the previous board automatically. The
entry is removed on uninstall, and a Task Manager disable is reflected as off.

**Data stays local by default**: settings in `%APPDATA%\InkTeach`, auto-archives in
`%LOCALAPPDATA%\InkTeach`, the roster in `%APPDATA%\InkTeach\Names.txt`. An update check runs
silently 8 seconds after launch and every 6 hours after that (it only fetches the release
manifest; nothing is uploaded). A small red dot appears on the ball / **More** button when a new
version is available, and you can also check manually under **More → Check for updates**. The
downloaded package's sha256 is verified before it replaces anything.

**Anonymous device & performance telemetry**: to count installs and diagnose stutter/compatibility,
InkTeach uploads an anonymous device card once a day — random install ID, version, UI language,
Windows country/region, first/last-use dates, OS/CPU/RAM/GPU/screen/DPI, frame rate/slow frames/
memory, and touch-count/area statistics. It does **not** collect IP, province/city, names, accounts,
courseware, homework, or screen content. From 9.9.0 it is **on by default with a single non-blocking
notice** (off by default in the EU/UK/Switzerland); turn it off under **Settings → About → Anonymous
device stats**. Turning it off stops uploads and deletes the old device card for that install ID.
See [PRIVACY.md](PRIVACY.md).

## Shortcuts (summary)

| Scope | Keys |
|---|---|
| Global | `Ctrl+Alt+Shift+T` pass-through (**press again to return to the pen, 9.3.2**) ｜ `Ctrl+Alt+Shift+X` quit ｜ `Ctrl+Alt+Shift+Q` radial palette (hold & flick; **works in pass-through too** — picking a sector exits it) |
| In-app | `Ctrl+P` pen ｜ `Ctrl+I` highlighter ｜ `Ctrl+L` laser ｜ `Ctrl+E` eraser ｜ `Ctrl+M` select ｜ `Ctrl+Shift+A` screenshot |
| Editing | `Ctrl+Z / Y` (also `Ctrl+Shift+Z`) undo / redo ｜ `Ctrl+A` select all ｜ `Ctrl+C / V` copy / paste ｜ `Delete / Backspace` ｜ `Esc` ｜ arrows nudge (`Shift` ×10; **with nothing selected, `←→` flip pages and `↑↓` scroll**) ｜ `Ctrl+= / Ctrl+-` scale selection (a burst merges into one undo step) |
| Other | `Ctrl+6` width ｜ `Ctrl+B` toggle board ｜ `Ctrl+Shift+C` clear current page ｜ `PageUp / PageDown` page |

Pressing the same tool key again only changes colour for pen/highlighter; eraser (whole-stroke/area)
and select (rectangle/lasso) subtypes are picked from the panel band. During a slideshow the tool
keys are temporarily promoted to global hotkeys; `←→` pages and `↑↓` scroll the canvas
(the wheel keeps scrolling within the current slide). Continuous nudging / scaling merges into a
single undo step.
Full table, change log and measured conflicts: [快捷键总表.md](记录归档/快捷键总表.md) (Chinese).

## Build & self-test

```powershell
# interactive (requires .NET 10 SDK)
dotnet run --project src/InkTeach -c Release

# key bindings (also checks docs match the code)
dotnet run --project src/InkTeach -c Release -- --keytest

# rendering verification + 10,000-stroke stress benchmark
dotnet run --project src/InkTeach -c Release -- --selftest 8

# functional suite (red/green) and performance suite (numbers only)
pwsh -File tools/bench/Run-FuncSuite.ps1
pwsh -File tools/bench/Run-PerfSuite.ps1
```

The self-tests don't rely on eyeballs: synthetic input plus pixel counting, covering the input
path, erasers, selection, capture, PowerPoint, timer/picker, export and auto-update across 60+
switches. **Every number has an assertion** and a failing run exits with code 1.
Full list in [开发笔记.md](记录归档/开发笔记.md) (Chinese).

## Architecture

```
InkTeach   host: CLI / self-test / benchmarks (double-click InkTeach.exe when published)
  ├ InkUi      product UI: ball ↔ toolbar, the centred "More" panel, classroom windows (all custom-drawn)
  └ InkEngine  engine: document model · input · rendering · hit-testing · storage · Win32
               the only contracts: IOverlayUi · IUiHost · IEngineCommands
```

- **Window**: borderless, always-on-top, never steals focus, never in the taskbar; pass-through uses
  a hit-test exemption (`WM_NCHITTEST → HTTRANSPARENT`) to hand the mouse to the app below.
- **Input**: `WM_POINTER` unifies pen / touch / mouse; a real pen's wet ink is delegated to the
  system compositor; touch has a guard so a second finger can't steal the stroke in progress, and
  the gesture / single-finger touch modes are described above.
- **Hit-testing**: a uniform spatial grid takes picking from O(strokes) to O(neighbouring cells)
  (measured 32× faster).
- **Engine / UI split**: the UI only knows three contracts, so swapping the whole UI cannot affect
  the engine (today `src/InkUi` is the one mounted).

## Documentation

| Document | Contents |
|---|---|
| [快捷键总表.md](记录归档/快捷键总表.md) | **Single source of truth for shortcuts**: every binding, its scope, the change log, measured registration conflicts (Chinese) |
| [开发笔记.md](记录归档/开发笔记.md) | Pitfalls, measured data, self-test inventory, release and auto-update details (Chinese) |
| [架构-分层与规则.md](记录归档/架构-分层与规则.md) | Layering, single-source discipline, self-test rules (Chinese) |
| [延时-实测与优化.md](记录归档/延时-实测与优化.md) | Per-scenario end-to-end latency measurements (Chinese) |
| [性能-内存与卡顿实测.md](记录归档/性能-内存与卡顿实测.md) | Memory accounting and hitch attribution (Chinese) |
| [调研-启动内存与WPF对比.md](记录归档/调研-启动内存与WPF对比.md) | Startup memory baseline and the Native AOT evaluation (Chinese) |
| [对标-微软墨迹栈与我们的架构.md](记录归档/对标-微软墨迹栈与我们的架构.md) | Capability comparison against WPF / UWP Ink (Chinese) |

## Licence

**Copyright (C) 2026 XueRenYi0**. InkTeach is released under the **GPL-3.0**
(see [LICENSE](LICENSE)): you may use, modify and redistribute it, and modified versions
must stay under GPL-3.0. **9.7.0 was briefly proprietary; from 9.8.0 it is GPL-3.0 again.**
9.6.0 and earlier were GPL-3.0 from the start.

Projects we took ideas from but copied no code from (Ink Canvas / Inkeys / perfect-freehand / $P and
others) are listed with their licences in
[src/InkEngine/THIRD-PARTY-NOTICES.md](src/InkEngine/THIRD-PARTY-NOTICES.md).
