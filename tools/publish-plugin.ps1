<#
打包插件离线/在线分发包，并生成 dist\plugins\plugins.json 清单（ADR-006）。

用法：
    powershell -ExecutionPolicy Bypass -File tools/publish-plugin.ps1 -Plugin pdfium
    powershell -ExecutionPolicy Bypass -File tools/publish-plugin.ps1 -Plugin ai
    powershell -ExecutionPolicy Bypass -File tools/publish-plugin.ps1 -Plugin doccam
    powershell -ExecutionPolicy Bypass -File tools/publish-plugin.ps1 -Plugin all -NoManifest
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet("pdfium", "ai", "doccam", "all")]
    [string]$Plugin,
    [switch]$NoManifest
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$outRoot = Join-Path $root "dist\plugins"
New-Item -ItemType Directory -Path $outRoot -Force | Out-Null

$hostProj = Join-Path $root "src\InkTeach\InkTeach.csproj"
$hostVer = (Select-String -Path $hostProj -Pattern '<Version>([^<]+)</Version>').Matches[0].Groups[1].Value
if (-not $hostVer) { $hostVer = "10.1.0" }

$sdkDir = Join-Path $env:USERPROFILE ".dotnet10"
if (-not (Test-Path (Join-Path $sdkDir "dotnet.exe"))) {
    $sdkDir = Join-Path $env:LOCALAPPDATA "Microsoft\dotnet"
}
if (Test-Path (Join-Path $sdkDir "dotnet.exe")) {
    $env:PATH = "$sdkDir;$env:PATH"
    if (-not $env:DOTNET_ROOT) { $env:DOTNET_ROOT = $sdkDir }
}

function Get-Sha256([string]$Path) {
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $fs = [System.IO.File]::OpenRead($Path)
        try { return ([System.BitConverter]::ToString($sha.ComputeHash($fs)) -replace '-', '').ToLowerInvariant() }
        finally { $fs.Dispose() }
    } finally { $sha.Dispose() }
}

$entries = @()

if ($Plugin -eq "pdfium" -or $Plugin -eq "all") {
    $dllSrc = Join-Path $root "vendor\pdfium-win-x64\bin\pdfium.dll"
    if (-not (Test-Path $dllSrc)) {
        throw "缺少 PDFium：$dllSrc（先跑 .\tools\fetch-pdfium.ps1）"
    }

    $ver = "157.0.8086.0"
    $pluginVer = "1.0.0"
    $stage = Join-Path $outRoot ".stage-pdfium"
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
    New-Item -ItemType Directory -Path $stage -Force | Out-Null

    Copy-Item $dllSrc (Join-Path $stage "pdfium.dll") -Force
    $licSrc = Join-Path $root "vendor\pdfium-win-x64\licenses"
    if (Test-Path $licSrc) {
        $licDst = Join-Path $stage "pdfium-licenses"
        New-Item -ItemType Directory -Path $licDst -Force | Out-Null
        Copy-Item (Join-Path $licSrc "*") $licDst -Force
        $licRoot = Join-Path $root "vendor\pdfium-win-x64\LICENSE"
        if (Test-Path $licRoot) { Copy-Item $licRoot (Join-Path $licDst "pdfium-binaries-MIT.txt") -Force }
        $verFile = Join-Path $root "vendor\pdfium-win-x64\VERSION"
        if (Test-Path $verFile) { Copy-Item $verFile (Join-Path $licDst "pdfium-VERSION.txt") -Force }
    }

    $manifestObj = [ordered]@{
        id             = "pdfium"
        name           = "PDF 批注引擎"
        version        = $ver
        pluginVersion  = $pluginVer
        kind           = 0
        description    = "支持打开、高清渲染与批注 PDF 课件（PDFium 原生组件，按需下载）。"
        minHostVersion = $hostVer
        sizeBytes      = (Get-Item $dllSrc).Length
        sha256         = ""
        url            = "https://github.com/XueRenYi0/InkTeach/releases/latest/download/inkteach-plugin-pdfium-$ver-win-x64.zip"
        cnUrl          = "https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/download/v$hostVer/inkteach-plugin-pdfium-$ver-win-x64.zip"
        entry          = "pdfium.dll"
        capabilities   = @("pdf.render")
    }
    $manifestJson = $manifestObj | ConvertTo-Json -Depth 4
    [System.IO.File]::WriteAllText((Join-Path $stage "plugin.json"), $manifestJson, (New-Object System.Text.UTF8Encoding($false)))

    $zipName = "inkteach-plugin-pdfium-$ver-win-x64.zip"
    $zipPath = Join-Path $outRoot $zipName
    if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
    Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zipPath -Force
    Remove-Item $stage -Recurse -Force

    $zipSha = Get-Sha256 $zipPath
    $zipLen = (Get-Item $zipPath).Length
    $manifestObj.sizeBytes = $zipLen
    $manifestObj.sha256 = $zipSha
    $entries += $manifestObj

    Write-Host ("插件打包完成：{0}（{1:N2} MB，sha256 {2}…）" -f $zipPath, ($zipLen / 1MB), $zipSha.Substring(0, 12)) -ForegroundColor Green
}

if ($Plugin -eq "ai" -or $Plugin -eq "all") {
    $aiProj = Join-Path $root "src\Plugins\InkPlugin.Ai\InkPlugin.Ai.csproj"
    $ver = "1.0.0"
    $stage = Join-Path $outRoot ".stage-ai"
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
    New-Item -ItemType Directory -Path $stage -Force | Out-Null

    $eap = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    & dotnet publish $aiProj -c Release -r win-x64 --self-contained true -p:PublishAot=true -p:PublishAsWinExe=true -p:DebugType=None -p:OptimizationPreference=Size -p:EventSourceSupport=false -p:UseSystemResourceKeys=true -p:HttpActivityPropagationSupport=false -p:MetricsSupport=false -p:MetadataUpdaterSupport=false -p:DebuggerSupport=false -o $stage --nologo -v q
    $pubCode = $LASTEXITCODE
    $ErrorActionPreference = $eap
    if ($pubCode -ne 0) { throw "InkPlugin.Ai 发布失败（退出码 $pubCode）" }

    Get-ChildItem $stage -Filter *.pdb -ErrorAction SilentlyContinue | Remove-Item -Force

    $manifestObj = [ordered]@{
        id             = "ai"
        name           = "AI 助手与公式引擎"
        version        = $ver
        kind           = 1
        description    = "支持 AI 题卡识别、LaTeX 公式高清渲染、识别作图与手写优化（按需下载）。"
        minHostVersion = $hostVer
        sizeBytes      = 0
        sha256         = ""
        url            = "https://github.com/XueRenYi0/InkTeach/releases/latest/download/inkteach-plugin-ai-$ver-win-x64.zip"
        cnUrl          = "https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/download/v$hostVer/inkteach-plugin-ai-$ver-win-x64.zip"
        entry          = "InkPlugin.Ai.exe"
        capabilities   = @("ai.ocr", "ai.card", "math.render")
    }
    $manifestJson = $manifestObj | ConvertTo-Json -Depth 4
    [System.IO.File]::WriteAllText((Join-Path $stage "plugin.json"), $manifestJson, (New-Object System.Text.UTF8Encoding($false)))

    $zipName = "inkteach-plugin-ai-$ver-win-x64.zip"
    $zipPath = Join-Path $outRoot $zipName
    if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
    Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zipPath -Force
    Remove-Item $stage -Recurse -Force

    $zipSha = Get-Sha256 $zipPath
    $zipLen = (Get-Item $zipPath).Length
    $manifestObj.sizeBytes = $zipLen
    $manifestObj.sha256 = $zipSha
    $entries += $manifestObj

    Write-Host ("插件打包完成：{0}（{1:N2} MB，sha256 {2}…）" -f $zipPath, ($zipLen / 1MB), $zipSha.Substring(0, 12)) -ForegroundColor Green
}

if ($Plugin -eq "doccam" -or $Plugin -eq "all") {
    $ver = "1.0.0"
    $stage = Join-Path $outRoot ".stage-doccam"
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
    New-Item -ItemType Directory -Path $stage -Force | Out-Null

    [System.IO.File]::WriteAllText((Join-Path $stage "doccam.manifest"), "doccam=$ver`n", (New-Object System.Text.UTF8Encoding($false)))

    $manifestObj = [ordered]@{
        id             = "doccam"
        name           = "视频展台"
        version        = $ver
        kind           = 0
        description    = "内嵌高清实物展台：多路摄像头、3/5秒延时拍照、相册/展台抽屉、对比教学与直接批注/发白板联动（毫秒秒开）。"
        minHostVersion = $hostVer
        sizeBytes      = 0
        sha256         = ""
        url            = "https://github.com/XueRenYi0/InkTeach/releases/latest/download/inkteach-plugin-doccam-$ver-win-x64.zip"
        cnUrl          = "https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/download/v$hostVer/inkteach-plugin-doccam-$ver-win-x64.zip"
        entry          = "doccam.manifest"
        capabilities   = @("doccam.preview", "doccam.capture", "doccam.compare")
    }
    $manifestJson = $manifestObj | ConvertTo-Json -Depth 4
    [System.IO.File]::WriteAllText((Join-Path $stage "plugin.json"), $manifestJson, (New-Object System.Text.UTF8Encoding($false)))

    $zipName = "inkteach-plugin-doccam-$ver-win-x64.zip"
    $zipPath = Join-Path $outRoot $zipName
    if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
    Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zipPath -Force
    Remove-Item $stage -Recurse -Force

    $zipSha = Get-Sha256 $zipPath
    $zipLen = (Get-Item $zipPath).Length
    $manifestObj.sizeBytes = $zipLen
    $manifestObj.sha256 = $zipSha
    $entries += $manifestObj

    Write-Host ("插件打包完成：{0}（{1:N2} KB，sha256 {2}…）" -f $zipPath, ($zipLen / 1KB), $zipSha.Substring(0, 12)) -ForegroundColor Green
}

$catalog = [ordered]@{
    schemaVersion = 1
    plugins       = $entries
}
$catalogJson = $catalog | ConvertTo-Json -Depth 6
$distCatalog = Join-Path $outRoot "plugins.json"
[System.IO.File]::WriteAllText($distCatalog, $catalogJson, (New-Object System.Text.UTF8Encoding($false)))
Write-Host "已写入清单：$distCatalog" -ForegroundColor Cyan

if (-not $NoManifest) {
    $rootCatalog = Join-Path $root "plugins.json"
    [System.IO.File]::WriteAllText($rootCatalog, $catalogJson, (New-Object System.Text.UTF8Encoding($false)))
    Write-Host "已同步仓库根清单：$rootCatalog" -ForegroundColor Yellow
}
