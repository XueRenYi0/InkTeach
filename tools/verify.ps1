<#
下一代分层自动化质检 + 视觉验收脚本。

用法：
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/verify.ps1 -Mode fast
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/verify.ps1 -Mode visual -SkipBuild
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/verify.ps1 -Mode full
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/verify.ps1 -Mode release -Exe dist\...\InkTeach.exe

输出：
    reports/verify/logs/<name>.log
    reports/verify/latest.json
    reports/verify/latest.md
    reports/verify/visual/*.png + gallery.html
#>

[CmdletBinding()]
param(
    [ValidateSet('fast', 'full', 'visual', 'release')]
    [string]$Mode = 'fast',
    [string]$Exe = '',
    [switch]$SkipBuild,
    [switch]$AllowJit
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }

$script:RepoRoot = Split-Path -Parent $PSScriptRoot
if (-not $Exe) {
    $Exe = Join-Path $script:RepoRoot 'src\InkTeach\bin\Release\net10.0-windows\InkTeach.exe'
}
elseif (-not [System.IO.Path]::IsPathRooted($Exe)) {
    $Exe = Join-Path $script:RepoRoot $Exe
}

$script:CheckAllScript = Join-Path $script:RepoRoot 'tools\check-all.ps1'
$script:ProjectPath = Join-Path $script:RepoRoot 'src\InkTeach\InkTeach.csproj'
$script:VerifyDir = Join-Path $script:RepoRoot 'reports\verify'
$script:LogsDir = Join-Path $script:VerifyDir 'logs'
$script:VisualDir = Join-Path $script:VerifyDir 'visual'
$script:Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$script:Suites = New-Object System.Collections.Generic.List[object]
$script:StartedAt = Get-Date
$script:RunId = [guid]::NewGuid().ToString('N').Substring(0, 8)
$script:RunTemp = Join-Path $env:TEMP ('inkteach-verify-run-' + $script:RunId)
[void](New-Item -ItemType Directory -Path $script:RunTemp -Force)

function Resolve-Dotnet {
    $candidate = Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet\dotnet.exe'
    if (Test-Path $candidate) { return $candidate }
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    return 'dotnet'
}

function Quote-ProcessArg([string]$s) {
    if ($null -eq $s) { return '""' }
    if ($s -notmatch '[\s"]') { return $s }
    return '"' + ($s -replace '"', '\"') + '"'
}

function Invoke-Process {
    param(
        [string]$FilePath,
        [string[]]$Arguments,
        [int]$TimeoutSec = 240,
        [string]$LogPath = '',
        [switch]$HiddenWindow
    )
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $FilePath
    $argText = ''
    if ($Arguments -and $Arguments.Count -gt 0) {
        $quoted = @()
        foreach ($a in $Arguments) { $quoted += (Quote-ProcessArg $a) }
        $argText = $quoted -join ' '
    }
    $psi.Arguments = $argText
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.StandardOutputEncoding = [System.Text.Encoding]::UTF8
    $psi.StandardErrorEncoding = [System.Text.Encoding]::UTF8
    $psi.WorkingDirectory = $script:RepoRoot
    if ($HiddenWindow) {
        $psi.CreateNoWindow = $true
        $psi.WindowStyle = [System.Diagnostics.ProcessWindowStyle]::Hidden
    }
    else {
        $psi.CreateNoWindow = $false
        $psi.WindowStyle = [System.Diagnostics.ProcessWindowStyle]::Hidden
    }
    try {
        $psi.EnvironmentVariables['INKTEACH_UNATTENDED'] = '1'
        $psi.EnvironmentVariables['INKTEACH_MUTEX_SUFFIX'] = ('verify-' + $script:RunId)
        $psi.EnvironmentVariables['TEMP'] = $script:RunTemp
        $psi.EnvironmentVariables['TMP'] = $script:RunTemp
    }
    catch { }

    $proc = New-Object System.Diagnostics.Process
    $proc.StartInfo = $psi
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    [void]$proc.Start()
    $outTask = $proc.StandardOutput.ReadToEndAsync()
    $errTask = $proc.StandardError.ReadToEndAsync()
    $timedOut = $false
    if (-not $proc.WaitForExit($TimeoutSec * 1000)) {
        $timedOut = $true
        try { & taskkill.exe /PID $proc.Id /T /F 2>&1 | Out-Null } catch { }
        try { $proc.Kill() } catch { }
        try { [void]$proc.WaitForExit(5000) } catch { }
    }
    $sw.Stop()
    $outText = ''
    $errText = ''
    try { $outText = $outTask.GetAwaiter().GetResult() } catch { }
    try { $errText = $errTask.GetAwaiter().GetResult() } catch { }
    $text = $outText
    if ($errText -and $errText.Trim().Length -gt 0) {
        if ($text.Length -gt 0 -and -not $text.EndsWith("`n")) { $text += "`n" }
        $text += $errText
    }
    if ($LogPath) {
        $dir = Split-Path -Parent $LogPath
        if ($dir -and -not (Test-Path $dir)) { [void](New-Item -ItemType Directory -Path $dir -Force) }
        [System.IO.File]::WriteAllText($LogPath, $text, $script:Utf8NoBom)
    }
    $code = -1
    if (-not $timedOut) {
        try { $code = $proc.ExitCode } catch { $code = -1 }
    }
    return [pscustomobject]@{
        ExitCode = $code
        TimedOut = $timedOut
        Text = $text
        DurationSeconds = [math]::Round($sw.Elapsed.TotalSeconds, 2)
    }
}

function Invoke-ChildScript {
    param(
        [string]$ScriptPath,
        [string[]]$ScriptArgs = @(),
        [int]$TimeoutSec = 240,
        [string]$LogPath = ''
    )
    $psExe = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    $argLiteral = ''
    if ($ScriptArgs -and $ScriptArgs.Count -gt 0) {
        $parts = @()
        foreach ($a in $ScriptArgs) {
            $safe = ([string]$a) -replace "'", "''"
            $parts += ("'" + $safe + "'")
        }
        $argLiteral = ' ' + ($parts -join ' ')
    }
    $scriptSafe = ($ScriptPath -replace "'", "''")
    $cmd = "`$ProgressPreference='SilentlyContinue'; [Console]::OutputEncoding=[System.Text.Encoding]::UTF8; & '$scriptSafe'$argLiteral; exit `$LASTEXITCODE"
    $encoded = [Convert]::ToBase64String([System.Text.Encoding]::Unicode.GetBytes($cmd))
    return Invoke-Process -FilePath $psExe -Arguments @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-EncodedCommand', $encoded) `
        -TimeoutSec $TimeoutSec -LogPath $LogPath -HiddenWindow
}

function Get-SuiteCounts {
    param([string]$Text)
    if (-not $Text) { return $null }
    $candidates = @()
    $patterns = @(
        @{ P = '结果[ \t]*[:：][ \t]*(\d+)[ \t]*项通过[ \t]*[,，][ \t]*(\d+)[ \t]*项失败'; Kind = 'pf'; A = 1; B = 2 },
        @{ P = '(\d+)[ \t]*项通过[ \t]*[,，][ \t]*(\d+)[ \t]*项失败'; Kind = 'pf'; A = 1; B = 2 },
        @{ P = '通过[ \t]*(\d+)[ \t]*项[ \t]*[,，]?[ \t]*失败[ \t]*(\d+)[ \t]*项'; Kind = 'pf'; A = 1; B = 2 },
        @{ P = '(\d+)[ \t]*项通过'; Kind = 'p0'; A = 1; B = 1 },
        @{ P = '(\d+)[ \t]*通过[ \t]*[/,，][ \t]*(\d+)[ \t]*失败'; Kind = 'pf'; A = 1; B = 2 },
        @{ P = '通过[ \t]*[:：]?[ \t]*(\d+)[ \t]*项?[ \t]*[,，/][ \t]*失败[ \t]*[:：]?[ \t]*(\d+)[ \t]*项?'; Kind = 'pf'; A = 1; B = 2 },
        @{ P = '(\d+)[ \t]*项?通过[ \t]*[/,，][ \t]*(\d+)[ \t]*项?失败'; Kind = 'pf'; A = 1; B = 2 },
        @{ P = '(?i)(\d+)[ \t]*passed[ \t]*[/,][ \t]*(\d+)[ \t]*failed'; Kind = 'pf'; A = 1; B = 2 },
        @{ P = '(?i)Passed[ \t]*[:：=][ \t]*(\d+).{0,30}?Failed[ \t]*[:：=][ \t]*(\d+)'; Kind = 'pf'; A = 1; B = 2 },
        @{ P = '(\d+)[ \t]*/[ \t]*(\d+)[ \t]*通过'; Kind = 'pt'; A = 1; B = 2 },
        @{ P = '(?i)startupcheck[ \t]+(\d+)[ \t]*/[ \t]*(\d+)'; Kind = 'pt'; A = 1; B = 2 },
        @{ P = '(?i)(\d+)[ \t]*/[ \t]*(\d+)[ \t]*passed'; Kind = 'pt'; A = 1; B = 2 },
        @{ P = 'PASS[ \t]*[:：][^\r\n]*?(\d+)[ \t]*项全过'; Kind = 'p0'; A = 1; B = 1 },
        @{ P = 'PASS[ \t]*[:：][^\r\n]*?共[ \t]*(\d+)[ \t]*项'; Kind = 'p0'; A = 1; B = 1 }
    )
    foreach ($pat in $patterns) {
        $opts = [System.Text.RegularExpressions.RegexOptions]::IgnoreCase
        $ms = [regex]::Matches($Text, $pat.P, $opts)
        if ($ms.Count -eq 0) { continue }
        $m = $ms[$ms.Count - 1]
        $a = [int]$m.Groups[$pat.A].Value
        $b = [int]$m.Groups[$pat.B].Value
        $pass = $a
        $fail = $b
        if ($pat.Kind -eq 'pt') { $fail = [Math]::Max(0, $b - $a) }
        if ($pat.Kind -eq 'p0') { $fail = 0 }
        $candidates += [pscustomobject]@{ Index = $m.Index; Pass = $pass; Fail = $fail }
    }
    if ($candidates.Count -eq 0) { return $null }
    $best = $candidates | Sort-Object Index -Descending | Select-Object -First 1
    return [pscustomobject]@{ Pass = $best.Pass; Fail = $best.Fail }
}

function Get-SummaryLine {
    param([string]$Text, $Counts)
    if ($Text) {
        $lines = @($Text -split "`r?`n")
        for ($i = $lines.Count - 1; $i -ge 0; $i--) {
            $line = ($lines[$i] -replace '\s+', ' ').Trim()
            if (-not $line) { continue }
            if ($line -match '结果\s*[:：]|合计|项通过|项失败|通过\s*[:：]?\s*\d|\d+\s*项?通过|Passed|passed\s*/|PASS\s*[:：]|FAIL\s*[:：]|check-all:|0 new warnings|Build succeeded') {
                if ($line.Length -gt 160) { $line = $line.Substring(0, 160) + '...' }
                return $line
            }
        }
        for ($i = $lines.Count - 1; $i -ge 0; $i--) {
            $line = ($lines[$i] -replace '\s+', ' ').Trim()
            if ($line) {
                if ($line.Length -gt 160) { $line = $line.Substring(0, 160) + '...' }
                return $line
            }
        }
    }
    if ($Counts) { return ("{0} passed, {1} failed" -f $Counts.Pass, $Counts.Fail) }
    return ''
}

function Add-Suite {
    param(
        [string]$Name,
        [string]$Arg,
        [string]$Status,
        [int]$ExitCode,
        [double]$Duration,
        [int]$PassCount,
        [int]$FailCount,
        [string]$Summary,
        [string]$LogFile
    )
    $script:Suites.Add([pscustomobject][ordered]@{
        name = $Name
        arg = $Arg
        status = $Status
        exitCode = $ExitCode
        durationSeconds = [math]::Round($Duration, 2)
        passCount = $PassCount
        failCount = $FailCount
        summary = $Summary
        logFile = $LogFile
    })
    $color = 'Gray'
    if ($Status -eq 'PASS') { $color = 'Green' }
    elseif ($Status -eq 'FAIL' -or $Status -eq 'TIMEOUT') { $color = 'Red' }
    elseif ($Status -eq 'SKIP') { $color = 'Yellow' }
    Write-Host ("[{0,-7}] {1,-24} exit={2,-4} {3,6:F2}s  {4}" -f $Status, $Name, $ExitCode, $Duration, $Summary) -ForegroundColor $color
}

function Record-ExecResult {
    param(
        [string]$Name,
        [string]$Arg,
        [string]$LogPath,
        $Result,
        [switch]$CheckAllSpecial
    )
    $text = [string]$Result.Text
    $counts = Get-SuiteCounts $text
    $pass = 0
    $fail = 0
    $status = 'PASS'
    if ($Result.TimedOut) { $status = 'TIMEOUT' }
    elseif ($Result.ExitCode -ne 0) { $status = 'FAIL' }

    $failMarker = $text -match '(?im)(^|\s)FAIL\s*[:：]' -or
                  $text -match 'FATAL' -or
                  $text -match '(?m)^\s*环境[^\r\n]*SKIP' -or
                  $text -match '(?<!\d)[1-9]\d*\s*项失败' -or
                  $text -match '失败\s*[:：]?\s*[1-9]\d*' -or
                  $text -match '(?<!\d)[1-9]\d*\s*项不对' -or
                  $text -match '(?<!\d)[1-9]\d*\s*不对'

    if ($CheckAllSpecial) {
        if ($text -match 'check-all:\s*PASS\s*\((\d+)\s*checks') {
            $pass = [int]$Matches[1]; $fail = 0
            if ($status -eq 'PASS') { $status = 'PASS' }
        }
        elseif ($status -ne 'PASS') {
            $pass = 0; $fail = 1
        }
        else {
            $status = 'FAIL'; $pass = 0; $fail = 1
        }
    }
    elseif ($counts) {
        $pass = $counts.Pass
        $fail = $counts.Fail
        if ($failMarker -and $fail -eq 0) { $fail = 1 }
        if ($fail -gt 0 -and $status -eq 'PASS') { $status = 'FAIL' }
    }
    else {
        if ($status -eq 'PASS' -and -not $failMarker) { $pass = 1; $fail = 0 }
        else {
            if ($status -eq 'PASS') { $status = 'FAIL' }
            if ($failMarker) { $pass = 0; $fail = 1 }
            else { $pass = 0; $fail = 1 }
        }
    }

    $summary = Get-SummaryLine -Text $text -Counts $counts
    if (-not $summary) { $summary = ("exit={0}" -f $Result.ExitCode) }
    Add-Suite -Name $Name -Arg $Arg -Status $status -ExitCode ([int]$Result.ExitCode) `
        -Duration ([double]$Result.DurationSeconds) -PassCount $pass -FailCount $fail `
        -Summary $summary -LogFile $LogPath
}

function Run-BuildRelease {
    $buildLog = Join-Path $script:LogsDir 'build.log'
    $dotnet = Resolve-Dotnet
    $argParts = @('build', $script:ProjectPath, '-c', 'Release', '-v', 'minimal')
    $argText = 'dotnet ' + (($argParts | ForEach-Object { Quote-ProcessArg $_ }) -join ' ')
    $res = Invoke-Process -FilePath $dotnet -Arguments $argParts -TimeoutSec 300 -LogPath $buildLog -HiddenWindow
    $text = [string]$res.Text
    $status = 'PASS'
    if ($res.TimedOut) { $status = 'TIMEOUT' }
    elseif ($res.ExitCode -ne 0) { $status = 'FAIL' }
    $warnCount = ([regex]::Matches($text, 'warning\s+(CS|MSB)\d+')).Count
    $errCount = ([regex]::Matches($text, 'error\s+(CS|MSB)?\d+')).Count
    if ($warnCount -gt 0 -and $res.ExitCode -eq 0) { $status = 'PASS' }
    $summary = ''
    if ($status -eq 'PASS') {
        $summary = ("0 errors, {0} warnings" -f $warnCount)
    }
    else {
        $summary = Get-SummaryLine -Text $text -Counts $null
        if (-not $summary) { $summary = ("exit={0}" -f $res.ExitCode) }
    }
    $passCount = 0; $failCount = 1
    if ($status -eq 'PASS') { $passCount = 1; $failCount = 0 }
    Add-Suite -Name 'build' -Arg $argText -Status $status -ExitCode ([int]$res.ExitCode) `
        -Duration ([double]$res.DurationSeconds) -PassCount $passCount -FailCount $failCount `
        -Summary $summary -LogFile $buildLog
    return ($status -eq 'PASS')
}

function Run-Fast {
    $checkLog = Join-Path $script:LogsDir 'check-all.log'
    $resCheck = Invoke-ChildScript -ScriptPath $script:CheckAllScript -TimeoutSec 300 -LogPath $checkLog
    Record-ExecResult -Name 'check-all' -Arg 'tools/check-all.ps1' -LogPath $checkLog -Result $resCheck -CheckAllSpecial

    if ($SkipBuild) {
        $skipLog = Join-Path $script:LogsDir 'build.log'
        [System.IO.File]::WriteAllText($skipLog, "build skipped (-SkipBuild)`r`n", $script:Utf8NoBom)
        Add-Suite -Name 'build' -Arg 'dotnet build src/InkTeach/InkTeach.csproj -c Release -v minimal' `
            -Status 'SKIP' -ExitCode 0 -Duration 0 -PassCount 0 -FailCount 0 `
            -Summary 'skipped (-SkipBuild)' -LogFile $skipLog
    }
    else {
        [void](Run-BuildRelease)
    }

    if (-not (Test-Path $Exe)) {
        $unitLog = Join-Path $script:LogsDir 'unittest.log'
        [System.IO.File]::WriteAllText($unitLog, "找不到可执行文件：$Exe`r`n", $script:Utf8NoBom)
        Add-Suite -Name 'unittest' -Arg '--unittest' -Status 'FAIL' -ExitCode -1 -Duration 0 `
            -PassCount 0 -FailCount 1 -Summary "找不到可执行文件：$Exe" -LogFile $unitLog
        return
    }
    $unitLog = Join-Path $script:LogsDir 'unittest.log'
    $resUnit = Invoke-Process -FilePath $Exe -Arguments @('--unittest') -TimeoutSec 180 -LogPath $unitLog
    Record-ExecResult -Name 'unittest' -Arg '--unittest' -LogPath $unitLog -Result $resUnit
}

function Run-Full {
    Run-Fast
    $tests = @(
        'profiletest', 'settingsaudit', 'radialtest', 'traytest', 'hidetest',
        'cardtest', 'secondarytest', 'keytest', 'startupcheck', 'historytest',
        'backuptest', 'notetest', 'shellforwardtest', 'freezetest', 'pagetest',
        'zoomtest', 'doctest', 'ppttest', 'paneltest'
    )
    foreach ($name in $tests) {
        if (-not (Test-Path $Exe)) {
            $log = Join-Path $script:LogsDir ($name + '.log')
            [System.IO.File]::WriteAllText($log, "找不到可执行文件：$Exe`r`n", $script:Utf8NoBom)
            Add-Suite -Name $name -Arg ("--" + $name) -Status 'FAIL' -ExitCode -1 -Duration 0 `
                -PassCount 0 -FailCount 1 -Summary "找不到可执行文件：$Exe" -LogFile $log
            continue
        }
        $log = Join-Path $script:LogsDir ($name + '.log')
        $arg = "--$name"
        $runArgs = @($arg)
        if ($name -ne 'startupcheck' -and $name -ne 'shellforwardtest') {
            $runArgs += '--allow-second-instance'
        }
        $res = Invoke-Process -FilePath $Exe -Arguments $runArgs -TimeoutSec 240 -LogPath $log
        Record-ExecResult -Name $name -Arg $arg -LogPath $log -Result $res
    }
}

function Reset-Directory {
    param([string]$Path)
    if (Test-Path -LiteralPath $Path) {
        Remove-Item -LiteralPath $Path -Recurse -Force -ErrorAction SilentlyContinue
    }
    [void](New-Item -ItemType Directory -Path $Path -Force)
}

function Write-FreshProfile {
    param([string]$DataDir)
    $profilesDir = Join-Path $DataDir 'profiles'
    [void](New-Item -ItemType Directory -Path $profilesDir -Force)
    $profileV2 = @'
{
  "schemaVersion": 1,
  "id": "default",
  "name": "默认",
  "icon": "preset:default",
  "baseTemplate": "default",
  "surfaces": {
    "mainBar": {
      "enabled": true,
      "template": "bar.horizontal",
      "tileStyle": "iconAboveText",
      "showLabels": true,
      "columns": 5,
      "autoColumns": true,
      "items": [
        "bar.ball",
        "tool.cursor",
        "board.toggle",
        "bar.divider.1",
        "tool.pen",
        "tool.eraser",
        "bar.divider.2",
        "tool.select",
        "panel.shapes",
        "bar.divider.3",
        "action.undo",
        "panel.more"
      ],
      "placement": {
        "anchor": "bottomCenter",
        "offsetX": 0,
        "offsetY": 0,
        "workArea": false,
        "attachTo": "",
        "side": "auto",
        "follow": true,
        "gap": 8
      }
    },
    "secondaryBar": {
      "enabled": false,
      "template": "bar.horizontal",
      "tileStyle": "iconAboveText",
      "showLabels": false,
      "columns": 5,
      "autoColumns": true,
      "items": [],
      "placement": {
        "anchor": "bottomCenter",
        "offsetX": 0,
        "offsetY": 0,
        "workArea": true,
        "attachTo": "mainBar",
        "side": "auto",
        "follow": true,
        "gap": 8
      }
    },
    "quickDisc": {
      "enabled": false,
      "template": "radial",
      "tileStyle": "iconAboveText",
      "showLabels": false,
      "columns": 5,
      "autoColumns": true,
      "items": [],
      "placement": {
        "anchor": "bottomRight",
        "offsetX": 16,
        "offsetY": 180,
        "workArea": true,
        "attachTo": "",
        "side": "auto",
        "follow": true,
        "gap": 8
      }
    }
  },
  "overrides": {},
  "preferences": {
    "ui.pageBarPos": "bottomCorners",
    "ui.assistiveDot": "1",
    "ui.customDividers": "1"
  }
}
'@
    [System.IO.File]::WriteAllText((Join-Path $profilesDir 'default.inkprofile.json'), $profileV2, $script:Utf8NoBom)
    [System.IO.File]::WriteAllText((Join-Path $profilesDir 'active.txt'), 'default', $script:Utf8NoBom)
}

function Write-VerticalProfile {
    param([string]$DataDir)
    $profilesDir = Join-Path $DataDir 'profiles'
    [void](New-Item -ItemType Directory -Path $profilesDir -Force)

    # 当前 Profile v2 实际读取 default.inkprofile.json：竖条 / 无文字 / 3 显式水平分割线。
    $profileV2 = @'
{
  "schemaVersion": 1,
  "id": "default",
  "name": "竖条",
  "icon": "preset:default",
  "baseTemplate": "default",
  "surfaces": {
    "mainBar": {
      "enabled": true,
      "template": "bar.vertical",
      "tileStyle": "iconAboveText",
      "showLabels": false,
      "columns": 5,
      "autoColumns": true,
      "items": [
        "bar.ball",
        "tool.cursor",
        "board.toggle",
        "bar.divider.1",
        "tool.pen",
        "tool.eraser",
        "bar.divider.2",
        "tool.select",
        "panel.shapes",
        "bar.divider.3",
        "action.undo",
        "panel.more"
      ],
      "placement": {
        "anchor": "midRight",
        "offsetX": 0,
        "offsetY": 0,
        "workArea": false,
        "attachTo": "",
        "side": "auto",
        "follow": true,
        "gap": 8
      }
    },
    "secondaryBar": {
      "enabled": false,
      "template": "bar.horizontal",
      "tileStyle": "iconAboveText",
      "showLabels": false,
      "columns": 5,
      "autoColumns": true,
      "items": [],
      "placement": {
        "anchor": "bottomCenter",
        "offsetX": 0,
        "offsetY": 0,
        "workArea": true,
        "attachTo": "mainBar",
        "side": "auto",
        "follow": true,
        "gap": 8
      }
    },
    "quickDisc": {
      "enabled": false,
      "template": "radial",
      "tileStyle": "iconAboveText",
      "showLabels": false,
      "columns": 5,
      "autoColumns": true,
      "items": [],
      "placement": {
        "anchor": "bottomRight",
        "offsetX": 16,
        "offsetY": 180,
        "workArea": true,
        "attachTo": "",
        "side": "auto",
        "follow": true,
        "gap": 8
      }
    }
  },
  "overrides": {},
  "preferences": {
    "ui.pageBarPos": "bottomCorners",
    "ui.assistiveDot": "1",
    "ui.customDividers": "1"
  }
}
'@
    [System.IO.File]::WriteAllText((Join-Path $profilesDir 'default.inkprofile.json'), $profileV2, $script:Utf8NoBom)
    [System.IO.File]::WriteAllText((Join-Path $profilesDir 'active.txt'), 'default', $script:Utf8NoBom)
}

function Convert-BmpToPng {
    param([string]$BmpPath, [string]$PngPath)
    Add-Type -AssemblyName System.Drawing
    $img = [System.Drawing.Image]::FromFile($BmpPath)
    try {
        $img.Save($PngPath, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $img.Dispose()
    }
    Remove-Item -LiteralPath $BmpPath -Force -ErrorAction SilentlyContinue
}

function Run-VisualShot {
    param(
        [string]$Name,
        [string[]]$Arguments,
        [string]$PngPath,
        [string]$BmpTempPath = '',
        [switch]$FreshReset
    )
    if ($FreshReset) { Reset-Directory -Path (Join-Path $script:VisualTmp 'fresh') }
    $log = Join-Path $script:LogsDir ($Name + '.log')
    $argDisplay = ''
    if ($Arguments.Count -gt 0) {
        $shown = @($Arguments | ForEach-Object { $_ })
        $argDisplay = ($shown -join ' ')
    }
    $res = Invoke-Process -FilePath $Exe -Arguments $Arguments -TimeoutSec 90 -LogPath $log
    $status = 'PASS'
    if ($res.TimedOut) { $status = 'TIMEOUT' }
    elseif ($res.ExitCode -ne 0) { $status = 'FAIL' }

    $summary = ''
    if ($BmpTempPath) {
        if (Test-Path -LiteralPath $BmpTempPath) {
            try { Convert-BmpToPng -BmpPath $BmpTempPath -PngPath $PngPath }
            catch {
                $status = 'FAIL'
                $summary = "BMP->PNG 失败：" + $_.Exception.Message
            }
        }
        elseif ($status -eq 'PASS') {
            $status = 'FAIL'
            $summary = "未产出 BMP：$BmpTempPath"
        }
    }

    $okFile = $false
    $size = 0
    if (Test-Path -LiteralPath $PngPath) {
        $size = (Get-Item -LiteralPath $PngPath).Length
        $okFile = $size -gt 1024
    }
    if (-not $okFile -and $status -eq 'PASS') {
        $status = 'FAIL'
        if (-not $summary) {
            if (Test-Path -LiteralPath $PngPath) { $summary = ("PNG 过小：{0} bytes" -f $size) }
            else { $summary = "缺少 PNG：$PngPath" }
        }
    }
    if (-not $summary) {
        if ($okFile) {
            $kb = [math]::Round($size / 1KB, 1)
            $summary = ("PNG {0} KB" -f $kb)
        }
        else {
            $summary = Get-SummaryLine -Text ([string]$res.Text) -Counts $null
            if (-not $summary) { $summary = ("exit={0}" -f $res.ExitCode) }
        }
    }
    $passCount = 0; $failCount = 1
    if ($status -eq 'PASS') { $passCount = 1; $failCount = 0 }
    Add-Suite -Name $Name -Arg $argDisplay -Status $status -ExitCode ([int]$res.ExitCode) `
        -Duration ([double]$res.DurationSeconds) -PassCount $passCount -FailCount $failCount `
        -Summary $summary -LogFile $log
    return ($status -eq 'PASS')
}

function Write-GalleryHtml {
    param([string]$Path, [string]$Timestamp)
    $shots = @(
        @{ File = '01-fresh-bar-horiz.png'; Title = '全新用户横条'; Desc = '横条带文字 + 3 条显式分割线（fresh 隔离 Profile）' },
        @{ File = '02-board-bar-finger.png'; Title = '白板主条'; Desc = '白板开启 + 新锐利单指「拖动」图标' },
        @{ File = '03-vert-bar-dividers.png'; Title = '竖条分割线'; Desc = '竖条无文字 + 3 条显式水平分割线' },
        @{ File = '04-more-home.png'; Title = '更多面板首页'; Desc = '4×2 快捷工具 + 统一素净底栏胶囊' },
        @{ File = '05-settings-toolbar.png'; Title = '工具栏设置'; Desc = '「设置 → 工具栏」显式 ·│· 分割线芯片' },
        @{ File = '06-settings-courseware-zorder.png'; Title = '课件与白板设置'; Desc = '「设置 → 课件」白板 / PDF 窗口置顶开关' },
        @{ File = '07-settings-quickradial-preview.png'; Title = '快捷呼出预览'; Desc = '「设置 → 快捷呼出」整屏 + 右侧实时预览圆盘' },
        @{ File = '08-radial-light-unified.png'; Title = '浅色双环呼出盘'; Desc = '浅色新版双环呼出盘（同源白板 / 激光笔图标）' },
        @{ File = '09-radial-dark-unified.png'; Title = '深色双环呼出盘'; Desc = '深色新版双环呼出盘（黑笔柔和圆托与避让箭头）' },
        @{ File = '10-pagebar-idle-fade.png'; Title = '翻页条待机半透明'; Desc = '白板汉字底图 + 待机 42% 翻页/缩放条（--pagebar-idle-fade）' }
    )

    $cardBuilder = New-Object System.Text.StringBuilder
    foreach ($s in $shots) {
        $full = Join-Path (Split-Path -Parent $Path) $s.File
        $sizeText = '缺失'
        if (Test-Path -LiteralPath $full) {
            $kb = [math]::Round((Get-Item -LiteralPath $full).Length / 1KB, 1)
            $sizeText = ("{0} KB" -f $kb)
        }
        [void]$cardBuilder.AppendLine(("      <figure data-caption=""{0} · {1}"">" -f $s.Title, $s.Desc))
        [void]$cardBuilder.AppendLine(("        <img loading=""lazy"" src=""{0}"" alt=""{0} · {1}"" />" -f $s.File, $s.Title))
        [void]$cardBuilder.AppendLine("        <figcaption>")
        [void]$cardBuilder.AppendLine(("          <strong>{0}</strong>" -f $s.Title))
        [void]$cardBuilder.AppendLine(("          <span>{0}</span>" -f $s.Desc))
        [void]$cardBuilder.AppendLine(("          <div class=""meta"">{0} · {1}</div>" -f $s.File, $sizeText))
        [void]$cardBuilder.AppendLine("        </figcaption>")
        [void]$cardBuilder.AppendLine("      </figure>")
    }

    $template = @'
<!DOCTYPE html>
<html lang="zh-CN">
<head>
<meta charset="utf-8" />
<meta name="viewport" content="width=device-width, initial-scale=1" />
<title>InkTeach 视觉验收图板</title>
<style>
  :root {
    color-scheme: light dark;
    --bg: #f4f6f9;
    --fg: #1c222b;
    --card: #ffffff;
    --muted: #5c6675;
    --border: #d7dde6;
    --shadow: 0 10px 28px rgba(20, 30, 50, 0.12);
    --overlay: rgba(10, 14, 20, 0.84);
  }
  @media (prefers-color-scheme: dark) {
    :root {
      --bg: #11151b;
      --fg: #e8edf5;
      --card: #1a2029;
      --muted: #9aa6b6;
      --border: #2d3746;
      --shadow: 0 10px 28px rgba(0, 0, 0, 0.45);
      --overlay: rgba(0, 0, 0, 0.88);
    }
  }
  * { box-sizing: border-box; }
  body {
    margin: 0;
    background: var(--bg);
    color: var(--fg);
    font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", "Microsoft YaHei UI", "PingFang SC", sans-serif;
    transition: background 0.2s ease, color 0.2s ease;
  }
  header {
    max-width: 1440px;
    margin: 0 auto;
    padding: 28px 24px 10px;
  }
  h1 { margin: 0 0 8px; font-size: 24px; letter-spacing: 0.2px; }
  .lead { margin: 0; color: var(--muted); font-size: 14px; line-height: 1.6; }
  .grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(300px, 1fr));
    gap: 18px;
    max-width: 1440px;
    margin: 0 auto;
    padding: 18px 24px 44px;
  }
  figure {
    margin: 0;
    background: var(--card);
    border: 1px solid var(--border);
    border-radius: 14px;
    overflow: hidden;
    cursor: zoom-in;
    box-shadow: 0 1px 2px rgba(0, 0, 0, 0.06);
    transition: transform 0.16s ease, box-shadow 0.16s ease;
  }
  figure:hover { transform: translateY(-2px); box-shadow: var(--shadow); }
  figure img {
    display: block;
    width: 100%;
    height: auto;
    background: #e9edf2;
  }
  @media (prefers-color-scheme: dark) {
    figure img { background: #232b36; }
  }
  figcaption { padding: 11px 13px 13px; }
  figcaption strong { display: block; font-size: 14px; margin-bottom: 4px; }
  figcaption span { display: block; font-size: 12px; line-height: 1.5; color: var(--muted); }
  .meta { margin-top: 8px; font-size: 11px; color: var(--muted); word-break: break-all; }
  #lightbox {
    position: fixed;
    inset: 0;
    z-index: 20;
    display: none;
    align-items: center;
    justify-content: center;
    flex-direction: column;
    padding: 24px;
    background: var(--overlay);
    cursor: zoom-out;
  }
  #lightbox.open { display: flex; }
  #lightbox img {
    max-width: 96vw;
    max-height: 84vh;
    border-radius: 10px;
    box-shadow: 0 18px 50px rgba(0, 0, 0, 0.55);
    background: #ffffff;
  }
  #lightbox .cap { margin-top: 12px; color: #ffffff; font-size: 14px; text-align: center; }
</style>
</head>
<body>
  <header>
    <h1>InkTeach 视觉验收图板</h1>
    <p class="lead">Mode visual · 10 张标准化 PNG 截图 · 点击任意卡片可放大预览 · 支持系统浅色 / 深色主题 · 生成时间 __TIME__</p>
  </header>
  <main class="grid">
__CARDS__  </main>
  <div id="lightbox" role="dialog" aria-modal="true">
    <img id="lightbox-img" src="" alt="" />
    <div class="cap" id="lightbox-cap"></div>
  </div>
  <script>
    (function () {
      var lb = document.getElementById('lightbox');
      var lbImg = document.getElementById('lightbox-img');
      var lbCap = document.getElementById('lightbox-cap');
      var cards = document.querySelectorAll('figure');
      for (var i = 0; i < cards.length; i++) {
        cards[i].addEventListener('click', function () {
          var img = this.querySelector('img');
          lbImg.src = img.getAttribute('src');
          lbImg.alt = img.getAttribute('alt') || '';
          lbCap.textContent = this.getAttribute('data-caption') || '';
          lb.classList.add('open');
        });
      }
      lb.addEventListener('click', function () { lb.classList.remove('open'); });
      document.addEventListener('keydown', function (e) {
        if (e.key === 'Escape') { lb.classList.remove('open'); }
      });
    })();
  </script>
</body>
</html>
'@
    $html = $template.Replace('__TIME__', $Timestamp).Replace('__CARDS__', $cardBuilder.ToString())
    [System.IO.File]::WriteAllText($Path, $html, $script:Utf8NoBom)
}

function Run-Visual {
    if (-not (Test-Path $Exe)) {
        if ($SkipBuild) {
            $log = Join-Path $script:LogsDir 'visual-build.log'
            [System.IO.File]::WriteAllText($log, "找不到可执行文件：$Exe（-SkipBuild 下不再编译）`r`n", $script:Utf8NoBom)
            Add-Suite -Name 'visual-build' -Arg 'dotnet build src/InkTeach/InkTeach.csproj -c Release' `
                -Status 'FAIL' -ExitCode -1 -Duration 0 -PassCount 0 -FailCount 1 `
                -Summary "找不到可执行文件：$Exe" -LogFile $log
            return
        }
        if (-not (Run-BuildRelease)) { return }
    }
    if (-not (Test-Path $script:VisualDir)) {
        [void](New-Item -ItemType Directory -Path $script:VisualDir -Force)
    }
    Get-ChildItem -LiteralPath $script:VisualDir -File -ErrorAction SilentlyContinue |
        Where-Object { $_.Extension -eq '.png' -or $_.Extension -eq '.bmp' -or $_.Extension -eq '.html' } |
        Remove-Item -Force -ErrorAction SilentlyContinue
    if (-not (Test-Path $script:LogsDir)) {
        [void](New-Item -ItemType Directory -Path $script:LogsDir -Force)
    }

    $script:VisualTmp = Join-Path $env:TEMP 'inkteach-verify-visual'
    Reset-Directory -Path $script:VisualTmp
    $fresh = Join-Path $script:VisualTmp 'fresh'
    $toolbar = Join-Path $script:VisualTmp 'toolbar'
    $courseware = Join-Path $script:VisualTmp 'courseware'
    $quick = Join-Path $script:VisualTmp 'quick'
    $vert = Join-Path $script:VisualTmp 'vert'
    $board = Join-Path $script:VisualTmp 'board'
    $more = Join-Path $script:VisualTmp 'more'
    $radialLight = Join-Path $script:VisualTmp 'radial-light'
    $radialDark = Join-Path $script:VisualTmp 'radial-dark'
    foreach ($d in @($fresh, $toolbar, $courseware, $quick, $vert, $board, $more, $radialLight, $radialDark)) {
        Reset-Directory -Path $d
    }
    Write-FreshProfile -DataDir $fresh
    Write-FreshProfile -DataDir $toolbar
    Write-FreshProfile -DataDir $courseware
    Write-FreshProfile -DataDir $quick
    Write-VerticalProfile -DataDir $vert

    $out01 = Join-Path $script:VisualDir '01-fresh-bar-horiz.png'
    $out02 = Join-Path $script:VisualDir '02-board-bar-finger.png'
    $out03 = Join-Path $script:VisualDir '03-vert-bar-dividers.png'
    $out04 = Join-Path $script:VisualDir '04-more-home.png'
    $out05 = Join-Path $script:VisualDir '05-settings-toolbar.png'
    $out06 = Join-Path $script:VisualDir '06-settings-courseware-zorder.png'
    $out07 = Join-Path $script:VisualDir '07-settings-quickradial-preview.png'
    $out08 = Join-Path $script:VisualDir '08-radial-light-unified.png'
    $out09 = Join-Path $script:VisualDir '09-radial-dark-unified.png'
    $out10 = Join-Path $script:VisualDir '10-pagebar-idle-fade.png'
    $tmp08 = Join-Path $script:VisualTmp '08-radial-light-unified.bmp'
    $tmp09 = Join-Path $script:VisualTmp '09-radial-dark-unified.bmp'

    $okList = New-Object System.Collections.Generic.List[bool]

    $okList.Add((Run-VisualShot -Name '01-fresh-bar-horiz' `
        -Arguments @('--panelshow', $out01, '--data-dir', $fresh, '--keep-profiles', '--profile', 'default', '--allow-second-instance') `
        -PngPath $out01))
    $okList.Add((Run-VisualShot -Name '02-board-bar-finger' `
        -Arguments @('--panelshow', $out02, '--board-on', '--data-dir', $board, '--keep-profiles', '--allow-second-instance') `
        -PngPath $out02))
    $okList.Add((Run-VisualShot -Name '03-vert-bar-dividers' `
        -Arguments @('--panelshow', $out03, '--data-dir', $vert, '--keep-profiles', '--profile', 'default', '--allow-second-instance') `
        -PngPath $out03))
    $okList.Add((Run-VisualShot -Name '04-more-home' `
        -Arguments @('--panelshow', $out04, '--more', '--data-dir', $more, '--keep-profiles', '--allow-second-instance') `
        -PngPath $out04))
    $okList.Add((Run-VisualShot -Name '05-settings-toolbar' `
        -Arguments @('--panelshow', $out05, '--more', '--page', '1', '--settingscat', '0', '--settings-tall', '760', '--data-dir', $toolbar, '--keep-profiles', '--profile', 'default', '--allow-second-instance') `
        -PngPath $out05))
    $okList.Add((Run-VisualShot -Name '06-settings-courseware-zorder' `
        -Arguments @('--panelshow', $out06, '--more', '--page', '1', '--settingscat', '2', '--settings-tall', '720', '--data-dir', $courseware, '--keep-profiles', '--profile', 'default', '--allow-second-instance') `
        -PngPath $out06))
    $okList.Add((Run-VisualShot -Name '07-settings-quickradial-preview' `
        -Arguments @('--panelshow', $out07, '--more', '--page', '1', '--settingscat', '1', '--settings-tall', '720', '--fullmore', '--data-dir', $quick, '--keep-profiles', '--profile', 'default', '--allow-second-instance') `
        -PngPath $out07))
    $okList.Add((Run-VisualShot -Name '08-radial-light-unified' `
        -Arguments @('--radialshow', $tmp08, '--dot', '--customsectors', '--data-dir', $radialLight, '--allow-second-instance') `
        -PngPath $out08 -BmpTempPath $tmp08))
    $okList.Add((Run-VisualShot -Name '09-radial-dark-unified' `
        -Arguments @('--radialshow', $tmp09, '--dot', '--customsectors', '--dark', '--data-dir', $radialDark, '--allow-second-instance') `
        -PngPath $out09 -BmpTempPath $tmp09))
    $okList.Add((Run-VisualShot -Name '10-pagebar-idle-fade' `
        -Arguments @('--panelshow', $out10, '--pagebar-idle-fade', '--data-dir', $fresh, '--allow-second-instance') `
        -PngPath $out10))

    $allPngOk = $true
    foreach ($b in $okList) { if (-not $b) { $allPngOk = $false } }
    $galleryPath = Join-Path $script:VisualDir 'gallery.html'
    $galleryLog = Join-Path $script:LogsDir 'gallery.log'
    $stamp = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
    $galleryOk = $false
    $galleryMsg = ''
    if ($allPngOk) {
        try {
            Write-GalleryHtml -Path $galleryPath -Timestamp $stamp
            if ((Test-Path -LiteralPath $galleryPath) -and ((Get-Item -LiteralPath $galleryPath).Length -gt 0)) {
                $galleryOk = $true
                $galleryMsg = ("gallery.html 已生成（{0} bytes）" -f (Get-Item -LiteralPath $galleryPath).Length)
            }
            else { $galleryMsg = 'gallery.html 未生成或为空' }
        }
        catch {
            $galleryMsg = 'gallery.html 生成失败：' + $_.Exception.Message
        }
    }
    else {
        # 即便有缺图也生成一份，方便看已产出的那一部分。
        try { Write-GalleryHtml -Path $galleryPath -Timestamp $stamp } catch { }
        $galleryMsg = '有 PNG 未通过校验，图板已标记为失败'
    }
    [System.IO.File]::WriteAllText($galleryLog, $galleryMsg + "`r`n", $script:Utf8NoBom)
    $gStatus = 'FAIL'
    if ($galleryOk) { $gStatus = 'PASS' }
    $gPass = 0; $gFail = 1
    if ($galleryOk) { $gPass = 1; $gFail = 0 }
    Add-Suite -Name 'gallery' -Arg 'reports/verify/visual/gallery.html' -Status $gStatus -ExitCode 0 `
        -Duration 0 -PassCount $gPass -FailCount $gFail -Summary $galleryMsg -LogFile $galleryLog

    # 跑完清理临时目录（含 Profile 与径向 BMP）。
    try {
        if (Test-Path -LiteralPath $script:VisualTmp) {
            Remove-Item -LiteralPath $script:VisualTmp -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
    catch { }

    $pngOkCount = 0
    foreach ($b in $okList) { if ($b) { $pngOkCount++ } }
    Write-Host ("视觉验收：{0}/10 PNG，gallery.html {1}" -f $pngOkCount, $(if ($galleryOk) { '已生成' } else { '未通过' })) -ForegroundColor Cyan
}

function Run-GateScript {
    param([string]$Name, [string]$ScriptPath, [string[]]$ScriptArgs)
    $log = Join-Path $script:LogsDir ($Name + '.log')
    $res = Invoke-ChildScript -ScriptPath $ScriptPath -ScriptArgs $ScriptArgs -TimeoutSec 360 -LogPath $log
    Record-ExecResult -Name $Name -Arg ((Split-Path -Leaf $ScriptPath) + ' ' + ($ScriptArgs -join ' ')) -LogPath $log -Result $res
}

function Write-Reports {
    $elapsed = [math]::Round(((Get-Date) - $script:StartedAt).TotalSeconds, 2)
    $timestamp = $script:StartedAt.ToString('o')
    $passedSuites = 0
    $failedSuites = 0
    foreach ($s in $script:Suites) {
        if ($s.status -eq 'PASS') { $passedSuites++ }
        elseif ($s.status -eq 'FAIL' -or $s.status -eq 'TIMEOUT') { $failedSuites++ }
    }

    $jsonReport = [ordered]@{
        mode = $Mode
        timestamp = $timestamp
        elapsedSeconds = $elapsed
        passedSuites = $passedSuites
        failedSuites = $failedSuites
        suites = @($script:Suites.ToArray())
    }
    $jsonPath = Join-Path $script:VerifyDir 'latest.json'
    $jsonText = ConvertTo-Json -InputObject $jsonReport -Depth 6
    [System.IO.File]::WriteAllText($jsonPath, $jsonText, $script:Utf8NoBom)

    function Escape-Md([string]$s) {
        if ($null -eq $s) { return '' }
        $x = ($s -replace '\r?\n', ' ')
        $x = $x -replace '\|', '\|'
        return $x
    }

    $md = New-Object System.Text.StringBuilder
    [void]$md.AppendLine("# InkTeach verify report")
    [void]$md.AppendLine("")
    [void]$md.AppendLine(('- **mode**: `{0}`' -f $Mode))
    [void]$md.AppendLine(("- **timestamp**: {0}" -f $timestamp))
    [void]$md.AppendLine(("- **elapsedSeconds**: {0}" -f $elapsed))
    [void]$md.AppendLine(("- **passedSuites**: {0}" -f $passedSuites))
    [void]$md.AppendLine(("- **failedSuites**: {0}" -f $failedSuites))
    [void]$md.AppendLine("")
    [void]$md.AppendLine("| Suite | Arg | Status | Exit | Duration (s) | Pass | Fail | Summary | Log |")
    [void]$md.AppendLine("| --- | --- | --- | ---: | ---: | ---: | ---: | --- | --- |")
    foreach ($s in $script:Suites) {
        $relLog = $s.logFile
        if ($relLog -and $relLog.StartsWith($script:RepoRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
            $relLog = $relLog.Substring($script:RepoRoot.Length).TrimStart('\').Replace('\', '/')
        }
        [void]$md.AppendLine(("| {0} | {1} | {2} | {3} | {4:F2} | {5} | {6} | {7} | {8} |" -f `
            (Escape-Md $s.name), (Escape-Md $s.arg), $s.status, $s.exitCode, $s.durationSeconds, `
            $s.passCount, $s.failCount, (Escape-Md $s.summary), $relLog))
    }
    $failed = @($script:Suites | Where-Object { $_.status -eq 'FAIL' -or $_.status -eq 'TIMEOUT' })
    [void]$md.AppendLine("")
    [void]$md.AppendLine("## 失败明细（前 5 行）")
    if ($failed.Count -eq 0) {
        [void]$md.AppendLine("无失败项。")
    }
    else {
        foreach ($f in $failed) {
            [void]$md.AppendLine("")
            [void]$md.AppendLine(("### {0} ({1}, exit={2})" -f $f.name, $f.status, $f.exitCode))
            $lines = @()
            if ($f.logFile -and (Test-Path -LiteralPath $f.logFile)) {
                try { $lines = [System.IO.File]::ReadAllLines($f.logFile, [System.Text.Encoding]::UTF8) } catch { $lines = @() }
            }
            $picked = @($lines | Where-Object { $_ -match 'FAIL|FATAL|失败|error|Error|TIMEOUT|缺少|未产出' } | Select-Object -First 5)
            if ($picked.Count -eq 0) {
                $picked = @($lines | Where-Object { $_.Trim().Length -gt 0 } | Select-Object -First 5)
            }
            if ($picked.Count -eq 0) { $picked = @('（日志为空）') }
            [void]$md.AppendLine("``````")
            foreach ($line in $picked) { [void]$md.AppendLine($line) }
            [void]$md.AppendLine("``````")
        }
    }
    $mdPath = Join-Path $script:VerifyDir 'latest.md'
    [System.IO.File]::WriteAllText($mdPath, $md.ToString(), $script:Utf8NoBom)

    Write-Host ''
    Write-Host ("=== verify {0} ===" -f $Mode) -ForegroundColor Cyan
    Write-Host ("  通过套件: {0}  失败套件: {1}  耗时: {2}s" -f $passedSuites, $failedSuites, $elapsed)
    Write-Host ("  报告: {0}" -f $jsonPath)
    Write-Host ("        {0}" -f $mdPath)
    try {
        if ($script:RunTemp -and (Test-Path -LiteralPath $script:RunTemp)) {
            Remove-Item -LiteralPath $script:RunTemp -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
    catch { }
    if ($failedSuites -gt 0) { return 1 }
    return 0
}

try {
    if (-not (Test-Path $script:VerifyDir)) { [void](New-Item -ItemType Directory -Path $script:VerifyDir -Force) }
    if (-not (Test-Path $script:LogsDir)) { [void](New-Item -ItemType Directory -Path $script:LogsDir -Force) }

    if ($Mode -eq 'fast') {
        Run-Fast
    }
    elseif ($Mode -eq 'full') {
        Run-Full
    }
    elseif ($Mode -eq 'visual') {
        Run-Visual
    }
    elseif ($Mode -eq 'release') {
        Run-Full
        Run-Visual
        $perfArgs = @('-Exe', $Exe)
        if ($AllowJit) { $perfArgs += '-AllowJit' }
        Run-GateScript -Name 'perf-gate' -ScriptPath (Join-Path $script:RepoRoot 'tools\perf-gate.ps1') -ScriptArgs $perfArgs
        Run-GateScript -Name 'latency-gate' -ScriptPath (Join-Path $script:RepoRoot 'tools\latency-gate.ps1') -ScriptArgs @('-Exe', $Exe)
    }
    $exitCode = Write-Reports
    exit $exitCode
}
catch {
    $errLog = Join-Path $script:LogsDir 'verify-error.log'
    $msg = $_.Exception.Message + "`r`n" + $_.ScriptStackTrace
    [System.IO.File]::WriteAllText($errLog, $msg, $script:Utf8NoBom)
    Add-Suite -Name 'verify-error' -Arg '' -Status 'FAIL' -ExitCode -1 -Duration 0 -PassCount 0 -FailCount 1 `
        -Summary $_.Exception.Message -LogFile $errLog
    $code = Write-Reports
    exit 1
}
