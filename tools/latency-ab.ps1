# 延迟对照实验：预测 / 湿墨托管 开与关
#
# 目的（用户 2026-12-08 要求）：
#   1. 开预测 vs 不开预测，延迟差多少？
#   2. 系统湿墨托管 vs 自己画湿墨，延迟差多少？
#   3. 快速模式下，"末端落后鼠标多远"（笔尖-墨尾距离）
#
# ⚠ 必须用 Start-Process 起（前台直接跑会拿不到焦点 → 0 样本，详见 latency-gate.ps1）。

param(
    [string]$Exe = "",
    [string]$OutDir = "",
    [int]$TimeoutSec = 180
)

$ErrorActionPreference = 'Stop'
$Utf8 = [System.Text.UTF8Encoding]::new($false)
$root = Split-Path $PSScriptRoot -Parent

if (-not $Exe) {
    $cands = @()
    Get-ChildItem (Join-Path $root 'dist') -Directory -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | ForEach-Object {
            $p = Join-Path $_.FullName 'InkTeach.exe'
            if (Test-Path $p) { $cands += $p }
        } | Out-Null
    $cands += (Join-Path $root 'src\InkTeach\bin\Release\net10.0-windows\InkTeach.exe')
    $Exe = $cands | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $Exe -or -not (Test-Path $Exe)) { throw "找不到 InkTeach.exe，请用 -Exe 指定。" }
$Exe = (Resolve-Path $Exe).Path

if (-not $OutDir) { $OutDir = Join-Path $root 'reports\latency-ab' }
New-Item -ItemType Directory $OutDir -Force | Out-Null

# 被测组合：名字 → 额外参数
$cases = @(
    @{ n = 'baseline';    a = @() }                          # 默认：预测关、湿墨自绘
    @{ n = 'predict';     a = @('--predict2') }              # 预测开
    @{ n = 'syswet';      a = @('--syswet') }                # 系统湿墨托管
    @{ n = 'syswet+pred'; a = @('--syswet', '--predict2') }   # 两个都开
)

function Parse-Latbench([string]$text) {
    $r = [ordered]@{}
    $r['p50']  = (Get-Num $text '合计[^\r\n]*?中位\s+([0-9]+\.[0-9]+)')
    $r['mean'] = (Get-Num $text '合计[^\r\n]*?均值\s+([0-9]+\.[0-9]+)')
    $r['p95']  = (Get-Num $text '合计[^\r\n]*?P95\s+([0-9]+\.[0-9]+)')
    $r['p99']  = (Get-Num $text '合计[^\r\n]*?P99\s+([0-9]+\.[0-9]+)')
    $r['max']  = (Get-Num $text '合计[^\r\n]*?最大\s+([0-9]+\.[0-9]+)')
    $r['inMsg']= (Get-Num $text '笔尖采样 → 收到消息：均值\s+([0-9]+\.[0-9]+)')
    $r['toPres']= (Get-Num $text '笔尖采样 → 调 Present：均值\s+([0-9]+\.[0-9]+)')
    $r['photon']= (Get-Num $text 'Present 返回 → 屏幕变色：均值\s+([0-9]+\.[0-9]+)')
    $n = 0
    foreach ($m in [regex]::Matches($text, '采到\s+(\d+)\s+条样本')) { $n += [int]$m.Groups[1].Value }
    $r['samples'] = $n
    # 笔画数：验证注入是否真的落墨（湿墨托管坏了会表现为"笔画数=0"或墨不出现）
    $strokes = (Get-Num $text '笔画数\s+(\d+)')
    $r['strokes'] = $strokes
    return $r
}

function Get-Num([string]$text, [string]$pattern) {
    $m = [regex]::Match($text, $pattern)
    if ($m.Success) { return [double]$m.Groups[1].Value }
    return $null
}

Write-Host ""
Write-Host "=== 延迟对照实验（预测 / 湿墨托管）===" -ForegroundColor Cyan
Write-Host "  被测：$Exe"
Write-Host ""

$rows = @()
foreach ($c in $cases) {
    Get-Process InkTeach -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 600

    $tag = $c.n
    $out = Join-Path $OutDir "latbench-$tag.txt"
    $err = Join-Path $OutDir "latbench-$tag.err.txt"
    $argList = @('--latbench') + $c.a

    Write-Host ("  [{0}] 跑 --latbench {1} ..." -f $tag, ($(if ($c.a.Count) { $c.a -join ' ' } else { '（默认参数）' }))) -ForegroundColor DarkGray

    $sw = [Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process -FilePath $Exe -ArgumentList $argList -PassThru `
                       -WindowStyle Normal -WorkingDirectory $root `
                       -RedirectStandardOutput $out -RedirectStandardError $err
    $done = $p.WaitForExit($TimeoutSec * 1000)
    if (-not $done) { try { $p.Kill() } catch { } }
    $sw.Stop()
    Get-Process InkTeach -ErrorAction SilentlyContinue | Stop-Process -Force

    $text = (Get-Content $out -Raw -Encoding UTF8 -ErrorAction SilentlyContinue)
    if (-not $text) { $text = "" }
    $text += "`n" + (Get-Content $err -Raw -Encoding UTF8 -ErrorAction SilentlyContinue)

    # 湿墨托管的直接证据：日志里那两行
    $wetLine = ($text -split "`r?`n" | Where-Object { $_ -match '湿墨呈现|委托墨迹轨迹' }) -join ' | '

    $r = Parse-Latbench $text
    $r['case'] = $tag
    $r['secs'] = [math]::Round($sw.Elapsed.TotalSeconds, 1)
    $r['wet'] = $wetLine
    $rows += [pscustomobject]$r

    Write-Host ("        中位 {0} / P99 {1} / 样本 {2} / 笔画 {3}" -f $r.p50, $r.p99, $r.samples, $r.strokes)
}

Write-Host ""
Write-Host "=== 结果对照 ===" -ForegroundColor Cyan
$rows | Format-Table -AutoSize case,
    @{n='中位';e={$_.p50}}, @{n='均值';e={$_.mean}}, @{n='P95';e={$_.p95}},
    @{n='P99';e={$_.p99}}, @{n='最大';e={$_.max}},
    @{n='到Present';e={$_.toPres}}, @{n='上屏';e={$_.photon}},
    @{n='样本';e={$_.samples}}, @{n='笔画';e={$_.strokes}} | Out-String -Width 200

# 相对基线的倍数
$base = $rows | Where-Object { $_.case -eq 'baseline' } | Select-Object -First 1
if ($base -and $base.p50 -gt 0) {
    Write-Host "相对 baseline（中位 $($base.p50)ms）的倍数：" -ForegroundColor Cyan
    foreach ($r in $rows) {
        if ($r.case -eq 'baseline') { continue }
        if ($null -eq $r.p50) { Write-Host ("  {0,-12} 没采到数据" -f $r.case); continue }
        $ratio = $r.p50 / $base.p50
        $flag = if ($ratio -lt 0.9) { '更快' } elseif ($ratio -gt 1.15) { '更慢' } else { '差不多' }
        Write-Host ("  {0,-12} {1,5:F2} 倍  {2}" -f $r.case, $ratio, $flag)
    }
}

Write-Host ""
Write-Host "湿墨/轨迹状态（确认开关真的生效了）：" -ForegroundColor Cyan
foreach ($r in $rows) {
    Write-Host ("  {0,-12} {1}" -f $r.case, $r.wet)
}

# 存档
$stamp = Get-Date -Format 'yyyy-MM-dd'
$md = Join-Path $OutDir "latency-ab-$stamp.md"
$lines = @("# 延迟对照实验 $stamp", "", "被测：``$Exe``", "")
$lines += "| 组合 | 中位 | 均值 | P95 | P99 | 最大 | 到Present | 上屏 | 样本 | 笔画 |"
$lines += "| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |"
foreach ($r in $rows) {
    $lines += "| $($r.case) | $($r.p50) | $($r.mean) | $($r.p95) | $($r.p99) | $($r.max) | $($r.toPres) | $($r.photon) | $($r.samples) | $($r.strokes) |"
}
$lines += ""
$lines += "湿墨/轨迹状态："
foreach ($r in $rows) { $lines += "- **$($r.case)**：$($r.wet)" }
[IO.File]::WriteAllLines($md, $lines, $Utf8)
Write-Host ""
Write-Host "  记录：$md" -ForegroundColor DarkGray
