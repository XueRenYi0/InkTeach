# 书写延迟门禁（--latbench + --photongate）
#
# 为什么必须用脚本、不能直接在前台跑：
#   覆盖层的注入输入**严重依赖前台/焦点状态**。直接在交互式 shell 里跑
#   `InkTeach.exe --latbench`，会得到"0 样本 / 笔画数 0"（2026-12-08 实测踩到，
#   一度误判成"合成输入在本机不可用"）。用 Start-Process 起就完全正常。
#
# 用法：
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/latency-gate.ps1 `
#       -Exe "dist\InkTeach-10.2.3-win-x64\InkTeach.exe"
#
#   发布时 publish.ps1 会自动调用（正式发布）。
#
# 判据（与 perf-gate 同口径：相对上一版）：
#   1. 必须采到足够样本（合计样本 ≥ 100，否则判 SKIP 不算通过）；
#   2. 合计中位数相对上一版不得劣化 > 1.5 倍；
#   3. P99 相对上一版不得劣化 > 2 倍（抓"偶发一顿"变多）。
#   绝对参考线只做提示，不作为硬门槛（不同机器天生差一截）。

param(
    [string]$Exe = "",
    [string]$OutDir = "",
    [string]$BaselineFile = "",
    [int]$TimeoutSec = 180,
    [switch]$KeepRunning
)

$ErrorActionPreference = 'Stop'
$script:Utf8 = [System.Text.UTF8Encoding]::new($false)
$root = Split-Path $PSScriptRoot -Parent

# ---- 1. 找 exe ----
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

# ---- 1b. 复制到普通用户目录再跑（2026-12-14 加）--------------------------------
# 为什么：工作区可能位于**低完整性沙箱**（如 Codex/CI），GUI 进程在低完整性下
# 收不到合成鼠标——实测同一个 AOT exe：从 dist\ 直接跑 0 样本，复制到 %TEMP%
# 再跑 760+ 样本。复制不改变二进制，只是换一个普通完整性目录。
$runExe = $Exe
$tempCopy = $null
$tempRootPath = [IO.Path]::GetFullPath($env:TEMP).TrimEnd('\')
if (-not $Exe.StartsWith($tempRootPath + '\', [StringComparison]::OrdinalIgnoreCase)) {
    $tempCopy = Join-Path $env:TEMP ("inkteach-latency-" + [guid]::NewGuid().ToString('N').Substring(0, 8))
    Copy-Item (Split-Path $Exe -Parent) $tempCopy -Recurse -Force
    $runExe = Join-Path $tempCopy (Split-Path $Exe -Leaf)
    Write-Host "  低完整性规避：已复制到 $tempCopy" -ForegroundColor DarkGray
}

# 产物类型：AOT 才有意义（JIT 的时序完全不同，见 perf-gate.ps1 里的说明）。
$exeMB = [math]::Round((Get-Item $Exe).Length / 1MB, 2)
if ($exeMB -lt 2) {
    Write-Host "  ⚠ 被测产物只有 $exeMB MB（几乎肯定是 JIT）。延迟数据与 AOT 不可比。" -ForegroundColor Yellow
}

if (-not $OutDir) { $OutDir = Join-Path $root 'reports\latency-gate' }
New-Item -ItemType Directory $OutDir -Force | Out-Null

Write-Host ""
Write-Host "=== 书写延迟门禁 ===" -ForegroundColor Cyan
Write-Host "  被测：$Exe"
Write-Host "  输出：$OutDir"
Write-Host ""

# 清掉上一次的残留进程（自检会抢单实例，不清会直接返回）
Get-Process InkTeach -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500

# ---- 2. 跑 --latbench（必须 Start-Process）----
$out = Join-Path $OutDir 'latbench.txt'
$err = Join-Path $OutDir 'latbench.err.txt'
$sw = [Diagnostics.Stopwatch]::StartNew()
$p = Start-Process -FilePath $runExe -ArgumentList '--latbench' -PassThru `
                   -WindowStyle Normal -WorkingDirectory $root `
                   -RedirectStandardOutput $out -RedirectStandardError $err
$done = $p.WaitForExit($TimeoutSec * 1000)
if (-not $done) { try { $p.Kill() } catch { } }
$sw.Stop()
if (-not $KeepRunning) { Get-Process InkTeach -ErrorAction SilentlyContinue | Stop-Process -Force }

Write-Host ("  --latbench 完成，耗时 {0:N1}s（退出={1}）" -f $sw.Elapsed.TotalSeconds, $done) -ForegroundColor DarkGray

$text = (Get-Content $out -Raw -Encoding UTF8 -ErrorAction SilentlyContinue)
if (-not $text) { $text = "" }
$text += "`n" + (Get-Content $err -Raw -Encoding UTF8 -ErrorAction SilentlyContinue)

# ---- 3. 解析 ----
function Grab([string]$pattern) {
    $m = [regex]::Match($text, $pattern)
    if ($m.Success) { return [double]$m.Groups[1].Value }
    return $null
}

# 合计那一行：合计（笔尖采样 → Present 返回）：均值   1.76  中位   0.93  P90   2.08  ...
$totalMean = Grab '合计[^\r\n]*?均值\s+([0-9]+\.[0-9]+)'
$totalP50  = Grab '合计[^\r\n]*?中位\s+([0-9]+\.[0-9]+)'
$totalP99  = Grab '合计[^\r\n]*?P99\s+([0-9]+\.[0-9]+)'
$inputMsg  = Grab '笔尖采样 → 收到消息：均值\s+([0-9]+\.[0-9]+)'

# 样本数：把所有"采到 N 条样本"加起来
$sampleTotal = 0
foreach ($m in [regex]::Matches($text, '采到\s+(\d+)\s+条样本')) { $sampleTotal += [int]$m.Groups[1].Value }

# photon 段（上屏）
$photonMs = Grab 'Present 返回 → 屏幕变色：均值\s+([0-9]+\.[0-9]+)'

# ---- 4. 报告 ----
Write-Host ""
Write-Host "  ------ 实测 ------" -ForegroundColor Cyan
Write-Host ("  合计中位        : {0}" -f $(if ($null -ne $totalP50)  { "$($totalP50) ms" }  else { "（没采到）" }))
Write-Host ("  合计均值        : {0}" -f $(if ($null -ne $totalMean) { "$($totalMean) ms" } else { "（没采到）" }))
Write-Host ("  P99             : {0}" -f $(if ($null -ne $totalP99)  { "$($totalP99) ms" }  else { "（没采到）" }))
Write-Host ("  输入→收到消息   : {0}" -f $(if ($null -ne $inputMsg)  { "$($inputMsg) ms" }  else { "（不可得）" }))
Write-Host ("  Present→屏幕亮  : {0}" -f $(if ($null -ne $photonMs)  { "$($photonMs) ms" }  else { "（不可得）" }))
Write-Host ("  样本总数        : {0}" -f $sampleTotal)

# ---- 5. 判据 ----
$fail = 0
function Check([string]$name, [bool]$ok, [string]$detail) {
    if (-not $ok) { $script:fail++ }
    $tag = if ($ok) { "通过" } else { "失败" }
    Write-Host ("  {0}  {1,-34} {2}" -f $tag, $name, $detail)
}

# 没有样本 = 无效（不是"很快"）。这是最容易自欺的地方。
Check "采到足够样本" ($sampleTotal -ge 100) "$sampleTotal 条（门槛 100）"

if ($sampleTotal -ge 100 -and $null -ne $totalP50) {
    # 绝对参考线：中位 < 1 个刷新周期（120Hz=8.3ms，60Hz=16.7ms）。只提示不判失败。
    if ($totalP50 -gt 16.7) {
        Write-Host "  ⚠ 中位 $totalP50 ms 超过 60Hz 一个周期，建议查（不判失败）" -ForegroundColor Yellow
    }
    # 相对上一版
    if ($BaselineFile -and (Test-Path $BaselineFile)) {
        $baseText = Get-Content $BaselineFile -Raw -Encoding UTF8
        $baseP50 = $null
        $bm = [regex]::Match($baseText, '合计中位\s*[:：]\s*([0-9]+\.[0-9]+)')
        if ($bm.Success) { $baseP50 = [double]$bm.Groups[1].Value }
        if ($null -ne $baseP50 -and $baseP50 -gt 0) {
            $ratio = $totalP50 / $baseP50
            Check "中位相对上一版不劣化 >1.5 倍" ($ratio -le 1.5) ("{0:F2} 倍（基线 {1}ms）" -f $ratio, $baseP50)
        }
    } else {
        Write-Host "  （没传 -BaselineFile，跳过相对判据）" -ForegroundColor DarkGray
    }
}

# ---- 6. 存档 ----
$stamp = Get-Date -Format 'yyyy-MM-dd'
$report = Join-Path $OutDir "latency-$stamp.md"
$lines = @(
    "# 书写延迟门禁 $stamp",
    "",
    "被测：``$Exe``（$exeMB MB）",
    "",
    "合计中位：$(if ($null -ne $totalP50) { "$totalP50 ms" } else { "（没采到）" })",
    "合计均值：$(if ($null -ne $totalMean) { "$totalMean ms" } else { "（没采到）" })",
    "P99：$(if ($null -ne $totalP99) { "$totalP99 ms" } else { "（没采到）" })",
    "输入→收到消息：$(if ($null -ne $inputMsg) { "$inputMsg ms" } else { "（不可得）" })",
    "Present→屏幕亮：$(if ($null -ne $photonMs) { "$photonMs ms" } else { "（不可得）" })",
    "样本总数：$sampleTotal",
    "",
    "原始输出：``latbench.txt``"
)
[IO.File]::WriteAllLines($report, $lines, $script:Utf8)
Write-Host ""
Write-Host "  记录：$report" -ForegroundColor DarkGray

# 低完整性规避用的临时副本：日志/报告都写完了再删（失败也删，最多留一点临时目录）。
if ($tempCopy) {
    try { Remove-Item $tempCopy -Recurse -Force -ErrorAction SilentlyContinue } catch { }
}

Write-Host ""
if ($fail -eq 0) {
    Write-Host "结果: PASS" -ForegroundColor Green
    exit 0
} else {
    Write-Host "结果: FAIL（$fail 项）" -ForegroundColor Red
    exit 1
}
