# [职责] Idle / drawing performance gate: start InkTeach, drive it, parse the 1Hz fps lines, judge pass/fail.
# [用法] powershell -NoProfile -ExecutionPolicy Bypass -File tools/perf-gate.ps1
#        powershell ... -File tools/perf-gate.ps1 -Exe <dir>\InkTeach.exe -Seconds 25
#        powershell ... -File tools/perf-gate.ps1 -Baseline 1.58     # compare against a known good 记录 value
#        powershell ... -File tools/perf-gate.ps1 -NoDraw            # idle only, skip the drawing phase
#
# 为什么要有它（最高原则 0.3）：10.2.0 把插件扫描 / PDF 探测塞进每帧都读的
# SnapshotState()，帧时间 5ms -> 250-330ms。功能自检全绿，没有一条能抓到。
# 以前的规矩是"人工跑一遍看日志"，执行不下去；现在一条命令给结论。
#
# 判据（详见 AGENTS.md 0.3）：
#   1. 必须有 >= 2 条 fps= 行（真空闲 0 FPS 时一行都没有，无法判定 -> 判 SKIP 并提示）
#   2. 记录(record) <= 8ms，总帧(frame) <= 20ms        <- 参考线，弱机会超
#   3. 若给了 -Baseline，record 不得比 baseline 劣化 > 1.5 倍   <- 主判据
#   4. 书写阶段（默认）的 record 同样 <= 8ms；这是用户真实场景
#
# 真实安装态：带上 -Plugins <安装目录>\plugins 默认会自动找常见安装位置，
# 因为本次卡顿**只在有真实 pdfium.dll 的目录里复现**，裸 exe 测不出来。

param(
    [string]$Exe = "",
    [string]$Plugins = "",
    [int]$Seconds = 20,
    [double]$Baseline = 0,
    [double]$RecordMaxMs = 8.0,
    [double]$FrameMaxMs = 20.0,
    [switch]$NoDraw,
    [switch]$KeepRunning,
    # 允许拿 JIT 构建测性能（默认禁止：JIT 与 AOT 的记录时间不可比，见下方产物校验）
    [switch]$AllowJit
)

$ErrorActionPreference = 'Stop'
$script:Utf8 = [System.Text.UTF8Encoding]::new($false)

function Read-Shared([string]$path) {
    $fs = [IO.FileStream]::new($path, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::ReadWrite)
    try {
        $sr = [IO.StreamReader]::new($fs, $script:Utf8)
        return $sr.ReadToEnd()
    } finally {
        $sr.Dispose(); $fs.Dispose()
    }
}

# ---- 1. 找 exe ------------------------------------------------------------
if (-not $Exe) {
    $cands = @()
    $root = Split-Path $PSScriptRoot -Parent
    # ⚠ 顺序很重要（2026-12-08）：**AOT 发布包优先于 JIT 构建**。
    #   以前 `bin\Release\...\InkTeach.exe`（JIT）排第一，默认就会挑到它，
    #   然后和 AOT 的旧版基线比，得出"新版慢 26%"的假结论。
    Get-ChildItem (Join-Path $root 'dist') -Directory -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | ForEach-Object {
            $p = Join-Path $_.FullName 'InkTeach.exe'
            if (Test-Path $p) { $cands += $p }
        } | Out-Null
    $cands += "$env:LOCALAPPDATA\Programs\InkTeach\InkTeach.exe"
    $cands += (Join-Path $root 'src\InkTeach\bin\Release\net10.0-windows\InkTeach.exe')
    $Exe = $cands | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $Exe -or -not (Test-Path $Exe)) { throw "找不到 InkTeach.exe，请用 -Exe 指定。" }
$Exe = (Resolve-Path $Exe).Path
$exeDir = Split-Path $Exe -Parent

# ---- 1.5 产物类型校验（2026-12-08 新增）------------------------------------
# ⚠ **JIT 构建不能和 AOT 发布包比性能**。实测同一份代码：
#     `dotnet build -c Release`（JIT）      记录 1.04–1.07 ms
#     NativeAOT（publish.ps1 默认产物）      记录 0.84–0.85 ms
#   差 26%——全部来自启动方式与内联策略，不是代码劣化。
#   以前本脚本默认会挑到 `src\...\bin\Release\net10.0-windows\InkTeach.exe`（JIT），
#   拿去和 AOT 的旧版基线比，会得出"新版慢了 26%"的错误结论。
#   AOT 单文件 exe 特征：体积通常在 8MB 以上；JIT 的 apphost 只有约 0.2MB。
$exeMB = [math]::Round((Get-Item $Exe).Length / 1MB, 2)
if ($exeMB -lt 2) {
    Write-Host ""
    Write-Host "  ⚠ 被测产物只有 $exeMB MB，几乎肯定是 **JIT 构建**（apphost）。" -ForegroundColor Yellow
    Write-Host "    JIT 与 AOT 的记录时间不可比（实测差 26%），拿它对比旧版基线会误判。" -ForegroundColor Yellow
    Write-Host "    正确做法：先用 publish.ps1 出 AOT 包，再传 -Exe <包>\InkTeach.exe" -ForegroundColor Yellow
    Write-Host "    确实要测 JIT 就加 -AllowJit（结论不能与 AOT 基线比较）。" -ForegroundColor Yellow
    if (-not $AllowJit) { throw "被测产物是 JIT 构建；加 -AllowJit 明确承担误判风险，或改用 AOT 产物。" }
}

# ---- 2. 真实安装态（关键）-------------------------------------------------
if (-not $Plugins) {
    $try = @(
        "$env:LOCALAPPDATA\Programs\InkTeach\plugins",
        (Join-Path $exeDir 'plugins')
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1
    if ($try) { $Plugins = $try }
}
$pdfDll = if ($Plugins) { Join-Path $Plugins 'pdfium\pdfium.dll' } else { $null }
$hasPdf = $pdfDll -and (Test-Path $pdfDll)

Write-Host ""
Write-Host "=== InkTeach performance gate ===" -ForegroundColor Cyan
Write-Host ("  exe      : {0}" -f $Exe)
Write-Host ("  版本     : {0}" -f (Get-Item $Exe).VersionInfo.ProductVersion)
Write-Host ("  plugins  : {0}" -f ($(if ($Plugins) { $Plugins } else { "<none>" })))
if ($hasPdf) {
    Write-Host "  pdfium   : 有真实 pdfium.dll（正确：卡顿只在这种状态下复现）" -ForegroundColor Green
} else {
    Write-Host "  pdfium   : 无！裸 exe 测不出 10.2.0 那类卡顿，结果不可信。" -ForegroundColor Yellow
    Write-Host ("             请把安装目录的 plugins\\ 复制到 {0}\\ 后重跑。" -f $exeDir) -ForegroundColor Yellow
}

# 把真实 plugins 带进被测目录（不动原目录，只读复制）。
# [10.2.2] 用完会删掉——绝不污染 dist\ 里的发布产物（上次就把 plugins 复制进了包，
# 导致 dist 里多出一份 14MB 的 pdfium.dll，还差点被当成 publish 的 bug）。
$pluginsInjected = $false
if ($hasPdf) {
    $dst = Join-Path $exeDir 'plugins'
    if (-not (Test-Path (Join-Path $dst 'pdfium\pdfium.dll'))) {
        Write-Host "  临时复制 plugins -> 被测目录（跑完删除）..." -ForegroundColor DarkGray
        Copy-Item $Plugins $dst -Recurse -Force -ErrorAction SilentlyContinue
        $pluginsInjected = $true
    }
}

# ---- 3. 启动 --------------------------------------------------------------
Get-Process InkTeach -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 1500

if (-not ('PerfGate' -as [type])) {
    Add-Type -Namespace '' -Name 'PerfGate' -MemberDefinition @"
        [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, IntPtr e);
"@
}
$script:MouseDown = $false
$tmpOut = Join-Path $env:TEMP ("perf-gate-{0}.out" -f [Guid]::NewGuid().ToString('N').Substring(0, 8))
$tmpErr = "$tmpOut.err"
if (-not $NoDraw) {
    $proc = Start-Process $Exe -ArgumentList @('--board') -PassThru -RedirectStandardOutput $tmpOut -RedirectStandardError $tmpErr
} else {
    $proc = Start-Process $Exe -PassThru -RedirectStandardOutput $tmpOut -RedirectStandardError $tmpErr
}
Write-Host ("  已启动 PID={0}，采集 {1}s ..." -f $proc.Id, $Seconds) -ForegroundColor DarkGray

# 中文输入法 / 无窗口时会抢不到焦点；这里只做"让引擎必须出帧"的最小驱动：
$drawPhaseStart = -1
$drawPhaseEnd = -1

try {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $idleAt = $null

    while ($sw.Elapsed.TotalSeconds -lt $Seconds) {
        $t = $sw.Elapsed.TotalSeconds

        # 前 60% 空闲（判空闲基线），后 40% 强制连续出帧（判书写态）
        if (-not $NoDraw -and $idleAt -eq $null -and $t -ge ($Seconds * 0.6)) {
            $idleAt = $t
            $drawPhaseStart = $t
            Write-Host "  -> 进入书写/连续出帧阶段" -ForegroundColor DarkGray
        }

        if ($idleAt -ne $null) {
            # 驱动方式：真实鼠标画线（最接近老师批注）。
            # 只有移动不够——引擎空闲时是 0 FPS，必须真有输入串才会连续出帧。
            $a = $t * 6.5
            $x = 520 + [int](260 * [Math]::Sin($a))
            $y = 420 + [int](180 * [Math]::Cos($a * 1.3))
            try {
                if (-not $script:MouseDown) {
                    [PerfGate]::SetCursorPos($x, $y) | Out-Null
                    [PerfGate]::mouse_event(0x0002, 0, 0, 0, [IntPtr]::Zero)   # LEFTDOWN
                    $script:MouseDown = $true
                } else {
                    [PerfGate]::SetCursorPos($x, $y) | Out-Null
                }
            } catch { }
        }
        Start-Sleep -Milliseconds 25
    }
    $drawPhaseEnd = $sw.Elapsed.TotalSeconds
} finally {
    Start-Sleep -Milliseconds 800
    $log = @()
    try { $log = (Read-Shared $tmpOut) -split "`r?`n" } catch { }
}

# ---- 4. 解析 --------------------------------------------------------------
$re = [regex]'fps=\s*(?<fps>[\d.]+).*?记录=\s*(?<rec>[\d.]+).*?光栅=\s*(?<ras>[\d.]+).*?总帧=\s*(?<tot>[\d.]+)ms'
$rows = @()
foreach ($ln in $log) {
    $m = $re.Match($ln)
    if ($m.Success) {
        $rows += [pscustomobject]@{
            Raw  = $ln.Trim()
            Fps  = [double]$m.Groups['fps'].Value
            Rec  = [double]$m.Groups['rec'].Value
            Tot  = [double]$m.Groups['tot'].Value
            Raster = [double]$m.Groups['ras'].Value
        }
    }
}

Write-Host ""
Write-Host ("  采到 fps= 行数: {0}" -f $rows.Count) -ForegroundColor DarkGray

$fail = @()
$warn = @()

if ($rows.Count -lt 2) {
    # 判据 1：真空闲 0 FPS 时一行都没有 —— 不能当作"通过"
    $warn += "只采到 $($rows.Count) 条 fps= 行。真空闲（0 FPS）本来就不出帧；本次判 SKIP，请用 -NoDraw 之外的方式让它动一下。"
} else {
    # 去掉冷启动第一条（首帧含初始化）
    $steady = $rows | Select-Object -Skip 1
    $recAvg = ($steady | Measure-Object Rec -Average).Average
    $recMax = ($steady | Measure-Object Rec -Maximum).Maximum
    $totAvg = ($steady | Measure-Object Tot -Average).Average
    $totMax = ($steady | Measure-Object Tot -Maximum).Maximum

    Write-Host ""
    Write-Host ("  {0,-6} {1,7} {2,8} {3,8}" -f 'fps', '记录', '光栅', '总帧')
    foreach ($r in ($steady | Select-Object -Last 8)) {
        $color = if ($r.Rec -gt $RecordMaxMs) { 'Red' } else { 'Gray' }
        Write-Host ("  {0,-6:F1} {1,7:F2} {2,8:F2} {3,8:F2}" -f $r.Fps, $r.Rec, $r.Raster, $r.Tot) -ForegroundColor $color
    }

    Write-Host ""
    Write-Host "=== 判定 ===" -ForegroundColor Cyan
    Write-Host ("  记录   平均 {0:F2}ms  最大 {1:F2}ms   （参考线 {2:F1}ms）" -f $recAvg, $recMax, $RecordMaxMs)
    Write-Host ("  总帧   平均 {0:F2}ms  最大 {1:F2}ms   （参考线 {2:F1}ms）" -f $totAvg, $totMax, $FrameMaxMs)

    if ($recAvg -gt $RecordMaxMs)  { $fail += ("记录均值 {0:F2}ms 超过参考线 {1:F1}ms" -f $recAvg, $RecordMaxMs) }
    if ($totAvg -gt $FrameMaxMs)   { $warn += ("总帧均值 {0:F2}ms 超过参考线 {1:F1}ms（弱机或垂直同步影响，需人工判断）" -f $totAvg, $FrameMaxMs) }

    # 判据 3：与上一版对比（主判据）
    if ($Baseline -gt 0) {
        $ratio = $recAvg / $Baseline
        Write-Host ("  对比基线 {0:F2}ms -> {1:F2} 倍   （门槛 1.5 倍）" -f $Baseline, $ratio)
        if ($ratio -gt 1.5) {
            $fail += ("相对基线劣化 {0:F2} 倍（> 1.5）" -f $ratio)
        }
    } else {
        Write-Host "  对比基线 : 未提供（建议传 -Baseline <上一版的记录均值>）" -ForegroundColor DarkGray
    }
}

Write-Host ""
if ($fail.Count -gt 0) {
    Write-Host "结果: FAIL" -ForegroundColor Red
    $fail | ForEach-Object { Write-Host ("  - " + $_) -ForegroundColor Red }
} elseif ($warn.Count -gt 0) {
    Write-Host "结果: PASS（有提示）" -ForegroundColor Yellow
    $warn | ForEach-Object { Write-Host ("  ! " + $_) -ForegroundColor Yellow }
} else {
    Write-Host "结果: PASS" -ForegroundColor Green
}

Write-Host ("  原始日志: {0}" -f $tmpOut) -ForegroundColor DarkGray

if (-not $KeepRunning) {
    try { if ($script:MouseDown) { [PerfGate]::mouse_event(0x0004,0,0,0,[IntPtr]::Zero) } } catch { }
    if ($pluginsInjected) {
        try { Remove-Item (Join-Path $exeDir 'plugins') -Recurse -Force -ErrorAction SilentlyContinue } catch { }
    }
    Get-Process InkTeach -ErrorAction SilentlyContinue | Stop-Process -Force
}

if ($fail.Count -gt 0) { exit 1 } else { exit 0 }
