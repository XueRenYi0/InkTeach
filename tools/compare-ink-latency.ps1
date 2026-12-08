# InkTeach vs Inkeys 书写延迟对比（准备脚本）
#
# 用途：在**同一台机器 + 同一个手写板**上，用**同一把尺子**量两个应用的书写延迟。
#       这是真机验收用的，不是 CI 门禁。
#
# 用法（真机，需人看屏幕确认墨出现了）：
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/compare-ink-latency.ps1 -App inkeys
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/compare-ink-latency.ps1 -App inkteach
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/compare-ink-latency.ps1 -App both
#
# 口径：把"屏幕上墨末端落后注入点多少像素"除以书写速度，得到等效延迟 ms。
#       两个应用用**完全相同**的注入轨迹、速度、抓屏窗口与对账算法。

param(
    [ValidateSet('inkteach','inkeys','both')]
    [string]$App = 'both',
    [double]$Speed = 3.0,
    [int]$Ms = 6000,
    [string]$InkTeachExe = "",
    [string]$InkeysExe = "",
    [string]$InkCompExe = "",
    [string]$OutDir = ""
)

$ErrorActionPreference = 'Stop'
$Utf8 = [System.Text.UTF8Encoding]::new($false)
$root = Split-Path $PSScriptRoot -Parent
$repoRoot = Split-Path $root -Parent

if (-not $OutDir) { $OutDir = Join-Path $root 'reports\ink-compare' }
New-Item -ItemType Directory $OutDir -Force | Out-Null

# ---- 找可执行 ----
if (-not $InkTeachExe) {
    $c = @()
    Get-ChildItem (Join-Path $root 'dist') -Directory -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | ForEach-Object {
            $p = Join-Path $_.FullName 'InkTeach.exe'
            if (Test-Path $p) { $c += $p }
        } | Out-Null
    $c += (Join-Path $root 'src\InkTeach\bin\Release\net10.0-windows\InkTeach.exe')
    $InkTeachExe = $c | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $InkeysExe) {
    $guess = @(
        (Join-Path $repoRoot '_refs\Inkeys-release\x64\Inkeys64\Inkeys.exe'),
        (Join-Path $repoRoot '_refs\Inkeys-release\x64\Inkeys.exe')
    )
    $InkeysExe = $guess | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $InkCompExe) {
    $guess = Join-Path $repoRoot '_refs\inkcomp\bin\Release\net10.0-windows\inkcomp.exe'
    if (Test-Path $guess) { $InkCompExe = $guess }
}

Write-Host ""
Write-Host "=== 书写延迟对比（同一把尺子）===" -ForegroundColor Cyan
Write-Host "  速度：$Speed px/ms   时长：$Ms ms"
Write-Host "  Inkeys  : $(if($InkeysExe){$InkeysExe}else{'（未找到）'})"
Write-Host "  InkTeach: $(if($InkTeachExe){$InkTeachExe}else{'（未找到）'})"
Write-Host "  探针    : $(if($InkCompExe){$InkCompExe}else{'（未找到，需先编译 _refs\inkcomp）'})"
Write-Host ""

if (-not $InkCompExe) {
    throw "找不到 inkcomp.exe。先在 _refs\inkcomp 里 dotnet build -c Release。"
}

function Run-One([string]$name, [string]$exe, [string]$targetCls, [string]$winTitle) {
    Write-Host "---- $name ----" -ForegroundColor Yellow
    if (-not $exe -or -not (Test-Path $exe)) { Write-Host "  跳过：找不到 $name 的可执行" -ForegroundColor DarkGray; return $null }

    Get-Process InkTeach,Inkeys -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 700

    # 启动目标应用。Inkeys 需要人先切到白板/批注模式并选品红笔；
    # InkTeach 用默认（白板 + 品红由 --inkgap 逻辑控制，但这里走外部探针，
    # 所以也建议在真机上手动先设好品红笔）。
    $proc = Start-Process -FilePath $exe -PassThru -WorkingDirectory (Split-Path $exe -Parent)
    Write-Host "  已启动 PID=$($proc.Id)，等 5 秒让它把窗口建好…" -ForegroundColor DarkGray
    Start-Sleep -Seconds 5

    # 列出它的顶层窗口类，方便核对 targetCls
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public class WinLister {
  public delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  public static string List(uint target){
    var sb2 = new StringBuilder();
    EnumWindows((h,l)=>{ uint pid; GetWindowThreadProcessId(h, out pid);
      if(pid==target && IsWindowVisible(h)){ var sb=new StringBuilder(256); GetClassName(h,sb,256);
        sb2.AppendLine("    " + h.ToString("X") + "  " + sb.ToString()); }
      return true; }, IntPtr.Zero);
    return sb2.ToString();
  }
}
'@ -ErrorAction SilentlyContinue

    $classes = [WinLister]::List([uint32]$proc.Id)
    Write-Host "  可见窗口类：" -ForegroundColor DarkGray
    if ($classes) { Write-Host $classes -ForegroundColor DarkGray } else { Write-Host "    （无）" -ForegroundColor DarkGray }

    if (-not $targetCls) {
        # 自动挑画板窗口：优先含 Drawpad，其次任何可见窗口
        $line = ($classes -split "`n" | Where-Object { $_ -match 'Drawpad' } | Select-Object -First 1)
        if ($line -and $line -match '^\s+\S+\s{2}(.+)$') { $targetCls = $Matches[1].Trim() }
    }

    $args = @('--speed', "$Speed", '--ms', "$Ms", '--color', '255,0,255')
    if ($targetCls) { $args = @('--target', $targetCls) + $args }

    Write-Host "  探针参数：$($args -join ' ')" -ForegroundColor DarkGray
    $out = Join-Path $OutDir "inkcomp-$name.txt"
    $p = Start-Process -FilePath $InkCompExe -ArgumentList $args -PassThru -WindowStyle Normal `
                       -RedirectStandardOutput $out -RedirectStandardError "$out.err" -Wait
    Start-Sleep -Milliseconds 400

    Get-Process InkTeach,Inkeys -ErrorAction SilentlyContinue | Stop-Process -Force

    $text = Get-Content $out -Raw -Encoding UTF8 -ErrorAction SilentlyContinue
    if ($text) { Write-Host $text }
    $m = [regex]::Match($text, 'INKCOMP_RESULT speed=([0-9.]+) gapPx=([0-9.]+) gapP90=([0-9.]+) latencyMs=([0-9.]+) samples=(\d+)')
    if ($m.Success) {
        return [pscustomobject]@{
            app = $name; speed = [double]$m.Groups[1].Value
            gapPx = [double]$m.Groups[2].Value; gapP90 = [double]$m.Groups[3].Value
            latencyMs = [double]$m.Groups[4].Value; samples = [int]$m.Groups[5].Value
            targetCls = $targetCls
        }
    }
    return $null
}

$results = @()
if ($App -in @('inkeys','both')) { $results += Run-One 'inkeys'  $InkeysExe  $null $null }
if ($App -in @('inkteach','both')) { $results += Run-One 'inkteach' $InkTeachExe $null $null }

Write-Host ""
Write-Host "=== 对比结果 ===" -ForegroundColor Cyan
$results | Format-Table -AutoSize app, targetCls, speed, gapPx, gapP90, latencyMs, samples | Out-String -Width 200

if ($results.Count -ge 2) {
    $a = $results | Where-Object { $_.app -eq 'inkeys' }
    $b = $results | Where-Object { $_.app -eq 'inkteach' }
    if ($a -and $b -and $b.latencyMs -gt 0) {
        $ratio = $a.latencyMs / $b.latencyMs
        Write-Host ("  Inkeys / InkTeach = {0:F2} 倍（>1 表示 Inkeys 更慢）" -f $ratio) -ForegroundColor Cyan
    }
}

$stamp = Get-Date -Format 'yyyy-MM-dd-HHmm'
$md = Join-Path $OutDir "compare-$stamp.md"
$lines = @("# 书写延迟对比 $stamp", "", "速度：$Speed px/ms  时长：$Ms ms", "")
$lines += "| 应用 | 窗口类 | 落后中位 | P90 | 等效延迟 | 样本 |"
$lines += "| --- | --- | ---: | ---: | ---: | ---: |"
foreach ($r in $results) {
    $lines += "| $($r.app) | $($r.targetCls) | $($r.gapPx) | $($r.gapP90) | $($r.latencyMs) ms | $($r.samples) |"
}
[IO.File]::WriteAllLines($md, $lines, $Utf8)
Write-Host ""
Write-Host "  记录：$md" -ForegroundColor DarkGray
