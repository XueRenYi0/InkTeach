# [职责] 视频展台实机性能采样（CPU / GPU / 内存）：先打开展台，再运行本脚本。
# [用法] powershell -NoProfile -ExecutionPolicy Bypass -File tools/perf-doccam.ps1 [-Seconds 20]
#
# 采样的是**当前正在运行的 InkTeach 进程**（取最新启动的那个）。
# GPU 用 Windows 自带的 "GPU Engine" 计数器按 PID 过滤；部分老显卡 / 远程桌面
# 没有这个计数器，脚本会显示 n/a，这时用任务管理器「性能 → GPU → 引擎」对照看。

param(
    [int]$Seconds = 20,
    [string]$ProcessName = "InkTeach",
    [int]$IntervalMs = 1000
)

$ErrorActionPreference = "Stop"
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }

$p = Get-Process $ProcessName -ErrorAction SilentlyContinue |
     Sort-Object StartTime -Descending | Select-Object -First 1
if (-not $p) {
    Write-Host "没找到 $ProcessName。请先启动 InkTeach → 打开「视频展台」，再运行本脚本。" -ForegroundColor Yellow
    exit 1
}

if ($Seconds -lt 2) { $Seconds = 2 }
if ($IntervalMs -lt 200) { $IntervalMs = 200 }

Write-Host ""
Write-Host "=== 视频展台性能采样 ===" -ForegroundColor Cyan
Write-Host ("进程: {0} (PID {1})  {2}" -f $p.ProcessName, $p.Id, $p.Path)
Write-Host ("时长: {0}s  采样间隔: {1}ms  逻辑核数: {2}" -f $Seconds, $IntervalMs, [Environment]::ProcessorCount)
Write-Host "请保持展台画面在动（或冻结帧），不要最小化。" -ForegroundColor DarkGray
Write-Host ""
Write-Host ("  {0,5} | {1,8} | {2,9} | {3,9} | {4,7}" -f "时间", "CPU%单核", "内存WS", "私有", "GPU%")
Write-Host ("  {0,5} | {1,8} | {2,9} | {3,9} | {4,7}" -f "-----", "--------", "---------", "---------", "-------")

$lastCpuMs = $p.TotalProcessorTime.TotalMilliseconds
$lastAt = [DateTime]::UtcNow
$wsSamples = New-Object System.Collections.Generic.List[double]
$privSamples = New-Object System.Collections.Generic.List[double]
$cpuSamples = New-Object System.Collections.Generic.List[double]
$gpuSamples = New-Object System.Collections.Generic.List[double]
$gpuOk = $true
$ticks = [Math]::Max(1, [int]($Seconds * 1000 / $IntervalMs))

for ($i = 1; $i -le $ticks; $i++) {
    Start-Sleep -Milliseconds $IntervalMs
    try { $p.Refresh() } catch { break }
    if ($p.HasExited) {
        Write-Host "  进程已退出，停止采样（展台可能被关闭）。" -ForegroundColor Yellow
        break
    }

    $now = [DateTime]::UtcNow
    $elapsedMs = ($now - $lastAt).TotalMilliseconds
    if ($elapsedMs -le 0) { $elapsedMs = $IntervalMs }
    $cpuMs = $p.TotalProcessorTime.TotalMilliseconds - $lastCpuMs
    $lastCpuMs = $p.TotalProcessorTime.TotalMilliseconds
    $lastAt = $now

    # 单核百分比：100% = 吃满一个核（低配机判断掉帧看这个，不按 16 核平均）
    $cpuPct = [Math]::Round($cpuMs / $elapsedMs * 100, 1)
    $wsMb = [Math]::Round($p.WorkingSet64 / 1048576.0, 1)
    $privMb = [Math]::Round($p.PrivateMemorySize64 / 1048576.0, 1)

    $gpuPct = $null
    if ($gpuOk) {
        try {
            $counter = Get-Counter '\GPU Engine(*)\Utilization Percentage' -ErrorAction Stop
            $engines = $counter.CounterSamples | Where-Object {
                $_.InstanceName -like "*pid_$($p.Id)_*"
            }
            if ($engines) {
                $gpuPct = [Math]::Round((($engines | Measure-Object -Property CookedValue -Sum).Sum), 1)
            } else {
                $gpuPct = 0.0
            }
        } catch {
            $gpuOk = $false
        }
    }

    $cpuSamples.Add($cpuPct)
    $wsSamples.Add($wsMb)
    $privSamples.Add($privMb)
    if ($null -ne $gpuPct) { $gpuSamples.Add([double]$gpuPct) }

    $gpuText = if ($null -eq $gpuPct) { "n/a" } else { "{0:F1}" -f $gpuPct }
    Write-Host ("  {0,5} | {1,8:F1} | {2,7:F1}MB | {3,7:F1}MB | {4,7}" -f `
        ("{0}s" -f [Math]::Round($i * $IntervalMs / 1000, 0)), $cpuPct, $wsMb, $privMb, $gpuText)
}

function Stat($list) {
    if ($list.Count -eq 0) { return $null }
    $avg = ($list | Measure-Object -Average).Average
    $max = ($list | Measure-Object -Maximum).Maximum
    return @{ Avg = $avg; Max = $max }
}

$cpuStat = Stat $cpuSamples
$wsStat = Stat $wsSamples
$privStat = Stat $privSamples
$gpuStat = Stat $gpuSamples

Write-Host ""
Write-Host "=== 汇总 ===" -ForegroundColor Cyan
if ($cpuStat) { Write-Host ("CPU   平均 {0:F1}%  峰值 {1:F1}%" -f $cpuStat.Avg, $cpuStat.Max) }
if ($wsStat)  { Write-Host ("内存  平均 {0:F1} MB  峰值 {1:F1} MB（工作集）" -f $wsStat.Avg, $wsStat.Max) }
if ($privStat){ Write-Host ("私有  平均 {0:F1} MB  峰值 {1:F1} MB" -f $privStat.Avg, $privStat.Max) }
if ($gpuStat) {
    Write-Host ("GPU   平均 {0:F1}%  峰值 {1:F1}%（所有引擎合计）" -f $gpuStat.Avg, $gpuStat.Max)
} else {
    Write-Host "GPU   n/a（系统没有 GPU Engine 计数器，或用的是远程桌面 / 老显卡）"
}
Write-Host ""
Write-Host "判读参考（展台 30fps）：" -ForegroundColor DarkGray
Write-Host "  · CPU 单核占用长期 > 60%：低配机可能掉帧，先降相机分辨率到 1080p；" -ForegroundColor DarkGray
Write-Host "  · 内存工作集 > 800MB：检查相册张数 / 长时间未退出展台；" -ForegroundColor DarkGray
Write-Host "  · GPU 3D 引擎长期 > 70%：减少全屏重绘或改为按脏区刷新。" -ForegroundColor DarkGray
