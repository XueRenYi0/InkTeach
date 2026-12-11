# 录屏（Windows Desktop Duplication / ddagrab，带鼠标指针）
#
# 为什么不用 gdigrab：GDI 拍不到 DirectComposition 覆盖层（我们的工具条/卡片/墨迹）。
# ddagrab 走 Desktop Duplication，拍到的是 DWM 合成后的最终桌面，工具条、光标、
# WPS/PPT 放映都能进画面。实测 2026-12-12。
#
# 用法：
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/video/record_screen.ps1 `
#       -Out reports/_video/clip.mp4 -Seconds 5 -Fps 120
#
# 提示：先 Start-Process 把 InkTeach 起好，再跑本脚本；录完再杀进程。
param(
    [Parameter(Mandatory = $true)][string]$Out,
    [int]$Seconds = 5,
    [int]$Fps = 120,
    [switch]$NoMouse
)

$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$outPath = if ([System.IO.Path]::IsPathRooted($Out)) { $Out } else { Join-Path $root $Out }
$dir = Split-Path $outPath -Parent
if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }

$ff = (Get-Command ffmpeg -ErrorAction SilentlyContinue).Source
if (-not $ff) {
    $cand = Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages" -Recurse -Filter ffmpeg.exe -ErrorAction SilentlyContinue |
            Select-Object -First 1
    if ($cand) { $ff = $cand.FullName }
}
if (-not $ff) { throw '找不到 ffmpeg.exe（装 Gyan.FFmpeg 或把 ffmpeg 放进 PATH）' }

$mouse = if ($NoMouse) { 0 } else { 1 }
Write-Host "录屏：$outPath（${Seconds}s @ ${Fps}fps，鼠标=$mouse）" -ForegroundColor Cyan

& $ff -y -hide_banner -loglevel warning `
    -f lavfi -i "ddagrab=framerate=${Fps}:draw_mouse=${mouse}" `
    -t $Seconds `
    -vf "hwdownload,format=bgra" `
    -c:v libx264 -preset ultrafast -crf 18 -pix_fmt yuv420p -movflags +faststart `
    $outPath

if ($LASTEXITCODE -ne 0 -or -not (Test-Path $outPath)) {
    throw "录屏失败（ffmpeg exit=$LASTEXITCODE）"
}
$item = Get-Item $outPath
Write-Host ("完成：{0}（{1:N1} MB）" -f $item.FullName, ($item.Length / 1MB)) -ForegroundColor Green

