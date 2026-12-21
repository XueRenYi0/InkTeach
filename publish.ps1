# =====================================================================================
#  发布脚本：把 InkTeach 打成一个**绿色版**目录（外加一个 zip）。
#
#  为什么做成绿色版而不是安装包（2026-09-27 定的）：
#    · 它不需要管理员权限（清单里没有 requireAdministrator，数据只写用户目录），
#      而教室 / 学校的机器往往锁着安装权限——**装不上就等于用不了**；
#    · 它的全部依赖就是系统自带的 Direct2D/DirectComposition（Vortice 那几个库都是
#      托管代码，没有要另装的 VC 运行库），自包含发布之后连 .NET 都不用装；
#    · "拷过去就能用、不想用了删掉"对"先给几个同事试试"这个阶段最省事。
#  等要发给不认识的老师、需要开始菜单入口和卸载时，再考虑 Inno Setup 那类安装包
#  （见 README 里"发布"那一节）。
#
#  用法（2026-10-05 起：**默认 AOT 原生版**；JIT 是附带选项）：
#    .\publish.ps1                 # 默认：NativeAOT 原生版（启动快约 100ms、约 11MB 单 exe、
#                                  #   免装 .NET；需要 VS Build Tools 的 C++ 工作负载）
#    .\publish.ps1 -Jit            # 附带：JIT/自包含版（保稳选项；产物大、启动稍慢）
#    .\publish.ps1 -SingleFile     # JIT 单文件版（AOT 产物本身就是单文件，会被忽略）
#    .\publish.ps1 -NoZip          # 不压 zip
#    .\publish.ps1 -SkipChecks     # 跳过 ADR-005 门禁（只给演练；正式发版不要加）
#
#  发版前置检查（2026-10-12 新规矩）：运行时自动做"代码 vs 文档对账"（tools\doc-audit.ps1），
#  清单落 dist\doc-audit-v<ver>.md，发布前逐项核对；-StrictDocs 在"代码有改动但文档零更新"时直接停。
#
#  门禁包（2026-12-10 起）：正式发布会自动再打一个带自检代码的 AOT 包
#  dist\InkTeach-gate-...，perf / photon / latency 门禁只跑它；正式包本身仍剔除
#  SelfTests / DevTools。门禁包不发布，发版后还能拿它跑真笔 `--penlive`。
# =====================================================================================
[CmdletBinding()]
param(
    [switch]$SingleFile,
    [switch]$NoZip,
    [switch]$NoSetup,
    [switch]$Jit,
    [switch]$Aot,
    # 演练专用（2026-10-07 加）：**不写仓库根 update.json、不刷 jsDelivr**。
    # 为什么要有它：线上更新清单就是仓库根那份（App 从 raw.githubusercontent 取），
    # 演练时写进去 = 把"还没发布的 zip 的 sha256"广播给所有用户（下载校验必失败）。
    [switch]$NoManifest,
    # 紧急/首次切换专用：让 stableVersion 直接等于本次版本（默认稳定版落后一版）。
    # 例：上一版 zip 有兼容问题，需要让所有老客户端（含旧换壳脚本）直接从稳定通道升到本次版本。
    [switch]$StableLatest,
    # 发版前置检查（2026-10-12 新规矩）：代码 vs 文档对账。
    # 默认跑一次并生成 dist\doc-audit-v<ver>.md；-StrictDocs 时"代码有改动但文档零更新"直接停。
    [switch]$StrictDocs,
    # 测试版命名（2026-10-14 用户定："以后像这种测试的，就弄成测试版，不要写 9.0.6，
    # 写'测试一''测试二'这样的"）。
    #   用法： .\publish.ps1 -Label 测试一
    # 传了它 = **测试版**：目录 / zip / 安装包统统用这个标签，而且
    #   · **不写"固定名副本"**（InkTeach-win-x64.zip / InkTeach-Setup.exe 是官网直链用的），
    #   · **不碰更新清单**（update.json / update-mirror.json / 仓库根那份），
    #   · 默认不装"安装包"（测试包发 zip 就够了，要就再加 -NoSetup:$false 那种没用——直接别传 NoSetup）。
    # 版本号仍是 csproj 里那个（自动更新要比它），**只是包名换了**。
    [string]$Label = "",
    # ADR-005 D5：默认先跑 check-all（索引/结构/告警门禁）。
    # 只有明确知道自己在干什么的演练才跳过；正式发版不要加。
    [switch]$SkipChecks,
    # ADR-006：正式发布默认剔除自检/开发工具代码；跑 AOT 冒烟（--unittest/--keytest）时传 -IncludeSelfTests。
    [switch]$IncludeSelfTests,
    # ADR-006 Step 2：PDFium 默认改为按需组件包，不随主包捆绑；需要打全量合包时可传 -BundlePdfium。
    [switch]$BundlePdfium,
    # 发布分支：**10.5.3 起默认且正式发布只用 Full**（预装 pdfium + ai 插件进便携 plugins\）。
    # Slim 保留为内部/历史兼容分支，正式发版不再使用（用户侧不再需要下载插件）。
    [ValidateSet("Slim", "Full")]
    [string]$Edition = "Full"
)
if ($Jit -and $Aot) { throw "-Jit 和 -Aot 只能选一个（默认就是 AOT）" }
$useAot = -not $Jit

$ErrorActionPreference = "Stop"

# SHA-256 用 .NET 直接算（2026-11-17 加）：
# 发 9.9.2 时 `Get-FileHash` 在 Windows PowerShell 5.1 上报"未识别"，害得 update.json 只能手工补。
# 这段在两个 PowerShell 版本里都一样，不依赖 cmdlet，顺便避开中文路径的怪问题。
function Get-Sha256([string]$Path) {
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $fs = [System.IO.File]::OpenRead($Path)
        try { return ([System.BitConverter]::ToString($sha.ComputeHash($fs)) -replace '-', '').ToLowerInvariant() }
        finally { $fs.Dispose() }
    } finally { $sha.Dispose() }
}

# ADR-005 D5：发版前门禁。check-all 内部已包含 Release build + 4 个索引检查 + 结构基线。
if (-not $SkipChecks) {
    & (Join-Path $PSScriptRoot "tools\check-all.ps1")
    if ($LASTEXITCODE -ne 0) { throw "check-all 未通过，发布中止（演练可加 -SkipChecks）" }
}

# 便携版 .NET 10 SDK：如果没在 PATH 里（本机全局是 9.x），垫到最前面——
# 否则 `dotnet publish` 会报 NETSDK1045（当前 SDK 不支持 net10.0）。
#
# 两处候选（2026-10-07 发布演练抓到：这台机器只有后者，而 PATH 里本来没有 dotnet，
# 于是 `& dotnet` 抛"找不到命令"、$LASTEXITCODE 又没被置错 → 一路走到读 PE 头才报
# 一个看不懂的错。"找不到 dotnet"必须在**调用之前**就明确报出来）：
$sdkDir = Join-Path $env:USERPROFILE ".dotnet10"
if (-not (Test-Path (Join-Path $sdkDir "dotnet.exe"))) {
    $sdkDir = Join-Path $env:LOCALAPPDATA "Microsoft\dotnet"
}
if (Test-Path (Join-Path $sdkDir "dotnet.exe")) {
    $env:PATH = "$sdkDir;$env:PATH"
    if (-not $env:DOTNET_ROOT) { $env:DOTNET_ROOT = $sdkDir }
}
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw "找不到 dotnet（试过 %USERPROFILE%\.dotnet10 和 %LOCALAPPDATA%\Microsoft\dotnet）。装 .NET 10 SDK 或把它的目录垫进 PATH。"
}

$root = $PSScriptRoot
$proj = Join-Path $root "src\InkTeach\InkTeach.csproj"

# ---- GitHub 仓库（2026-11-17 起：**回到最早那个公开仓库**）---------------------------------
#
#   源码、tag、Release 附件、更新清单**全在 `XueRenYi0/InkTeach`**（源码公开、GPL-3.0）。
#   私有的 `InkTeach-Source` 那套不再用；旧的 `InkTeach-Releases` 只保留一条
#   **过渡清单**（`update.json`），让 9.7–9.9.2 的老客户端还能看到新版、换到新地址。
#
#   ⚠ **这台机器实测连不上 github.com**（2026-09-29；gitee.com 正常）。教室机器多半
#     也是同一个网络环境——更稳的两条路（发布脚本不用改，App 端见 README「自动更新」）：
#       局域网共享：settings.json 里 `update.url` 填 `\\教室服务器\InkTeach`
#       对象存储：  同上，填 `https://<桶>.oss-cn-….aliyuncs.com`
$ghOwner = "XueRenYi0"
$ghRepo  = "InkTeach"

# 自动更新的来源前缀在下面读到版本号之后再拼（要带 tag）。
$updateBase = ""

# 国内镜像（GitCode：**只放发行版附件，不推源码**）。
# 配了它：① 清单里多写一个 "cn"（App 优先从国内下 zip）；② 生成 dist\update-mirror.json 留档；
#        ③ 官网的国内直链也用它。留空 = 不做国内镜像。
$mirrorOwnerRepo  = "XueRenYI0/InkTeach-Releases"
$mirrorReleaseBase = if ($mirrorOwnerRepo) { "https://gitcode.com/$mirrorOwnerRepo/releases/download" } else { "" }

# ---- 版本号从工程里读，不在这里再写一份（写两份迟早对不上）----------------------------
$ver = (Select-String -Path $proj -Pattern '<Version>([^<]+)</Version>').Matches[0].Groups[1].Value
if (-not $ver) { throw "没能从 $proj 里读到 <Version>" }

# 自动更新的来源前缀（读过版本号之后拼，带 tag）。留空 = 不发 update.json。
# **按 tag 精确指向**（不是 `latest`）：刚发版时 `latest` 可能还是上一版，精确地址一上传就能下。
$updateBase = "https://github.com/$ghOwner/$ghRepo/releases/download/v$ver"

# 测试版标签（见 -Label 的说明）：包名用它，清单/固定名副本一律不碰。
$isTest = $Label.Length -gt 0
if ($isTest -and $Label -match '[\\/:*?"<>|]') { throw "-Label 里不能有文件名非法字符：$Label" }
$pkgTag = if ($isTest) { $Label } else { $ver }
$isFull = $Edition -eq "Full"
# 10.5.3 起 Full 成为唯一正式分支：**不再带 -full 后缀**，直接用稳定名发。
# Slim 已不用于正式发布，加 -slim 防止误覆盖正式包名。
$editionSuffix = if ($isFull) { "" } else { "-slim" }
if (-not $isFull -and -not $isTest)
{
    throw "10.6.0 起正式发布只出全量版；Slim 仅保留给 -Label 内部测试。"
}
if ($isTest) {
    Write-Host "测试版：包名用“$Label”，不写固定名副本、不碰更新清单" -ForegroundColor Yellow
    $NoSetup = $true          # 测试包发 zip；安装包是正式发布的事
}
$name = "InkTeach-$pkgTag$editionSuffix-win-x64" + $(if ($Jit) { "-jit" } else { "" })
$outDir = Join-Path $root "dist\$name"
Write-Host "发布 $name（版本分支：$Edition）" -ForegroundColor Cyan

# ---- 发版前置检查（2026-10-12 新规矩）：代码 vs 文档对账 ---------------------------------
#  "上一版 tag → 现在"改了什么代码、动了哪些文档；清单落 dist\doc-audit-v<ver>.md。
#  发布前**打开清单逐项核对**（规矩全文见 记录归档\优化记录\发版历史.md 顶部）。
#  -StrictDocs：区间内"代码有改动但文档零更新"时直接停（防漏更）。
$audit = Join-Path $root "tools\doc-audit.ps1"
if (Test-Path $audit) {
    Write-Host "发版前置检查：代码/文档对账…" -ForegroundColor Cyan
    & $audit -Out (Join-Path $root "dist\doc-audit-$pkgTag.md") -Strict:$StrictDocs
    $auditCode = $LASTEXITCODE
    Write-Host "  对账清单已生成：dist\doc-audit-$pkgTag.md —— 发布前逐项核对（尤其 src/ 改动对应的文档）" -ForegroundColor Yellow
    if ($auditCode -ne 0) {
        throw "对账未通过（-StrictDocs：代码有改动但文档零更新）。先补文档；确属无需更新时去掉 -StrictDocs 再发。"
    }
} else {
    Write-Host "  （未找到 tools\doc-audit.ps1：跳过对账；旧检出上属正常）" -ForegroundColor DarkGray
}

# ---- 图标必须先在（它是 --makeicon 生成的，跟着仓库走）--------------------------------
$ico = Join-Path $root "src\InkTeach\assets\InkTeach.ico"
if (-not (Test-Path $ico)) {
    throw "缺少程序图标 $ico。先生成：dotnet run --project src/InkTeach -c Release -- --makeicon src\InkTeach\assets\InkTeach.ico"
}

# ---- 清掉上一次的产物（免得旧 dll 混在里面，那种"改了没生效"最难查）------------------
#
# ⚠ **不要写成 `Remove-Item $outDir -Recurse -Force`**（2026-09-28 踩过，代价是整包被清空）：
#   那个命令是"先把子文件全删掉、再删目录本身"。而目录本身只要被任何进程占着
#   （资源管理器正开着那个文件夹、或者 InkTrail 还在跑），最后一步就会失败——
#   于是脚本报错退出，可**里面的文件已经没了**，留下一个空壳目录。
#
# 正确做法：**先整体改名**（原子操作，不动内容），改不动就干干净净地报错退出；
# 改名成功之后那个 `-old-xxx` 目录才慢慢删（删不掉也只是留下一点垃圾，不影响这次发布）。
if (Test-Path $outDir) {
    # 在非系统盘试用发行目录会创建真实用户数据。不能把它当成旧产物一起改名、删除。
    if (Test-Path -LiteralPath (Join-Path $outDir 'InkTeach-data')) {
        throw "发布目录包含用户数据，已原样保留：$outDir。请使用不同的 -Label 发布到新目录。"
    }
    $leaf = Split-Path $outDir -Leaf
    $trash = Join-Path (Split-Path $outDir -Parent) ("$leaf-old-" + [guid]::NewGuid().ToString('N').Substring(0, 6))
    try {
        Rename-Item -LiteralPath $outDir -NewName (Split-Path $trash -Leaf) -ErrorAction Stop
    } catch {
        throw ("发布目录被占用，先关掉它再试：`n  $outDir`n" +
               "（资源管理器开着这个文件夹、或者 InkTeach 还在运行都会占住它。改名这一步没动任何文件，重试即可。）")
    }
    Remove-Item -LiteralPath $trash -Recurse -Force -ErrorAction SilentlyContinue
}
New-Item -ItemType Directory -Path $outDir -Force | Out-Null

# ---- 发布 -----------------------------------------------------------------------------
#  几个参数各自的理由：
#    --self-contained true     目标机器不用装 .NET（这是"绿色版"的一半含义）
#    PublishAsWinExe=true      双击启动**不弹黑框**。用自定义开关而不是直接写
#                              OutputType=WinExe：后者是 MSBuild 的全局属性，会一起传给
#                              InkEngine / InkUi（库，没有 Main）→ 整个构建报 CS5001。
#    DebugType=None            不带 .pdb（少几个文件、也不暴露内部符号）
# 全量版把 pdfium 放进 plugins\pdfium（应用优先从插件目录加载）；
# **不再同时在 exe 同目录放一份**——两份 7.5MB 的 pdfium.dll 会被结构断言判重复，
# 也让全量包白白大 7MB。Slim 仍可用 -BundlePdfium 单独请求“exe 同目录”模式。
$bundlePdfiumForPublish = $false
if ($isFull) {
    $pluginDist = Join-Path $root "dist\plugins"
    $pdfZip = Get-ChildItem $pluginDist -Filter "inkteach-plugin-pdfium-*.zip" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    $aiZip  = Get-ChildItem $pluginDist -Filter "inkteach-plugin-ai-*.zip"     -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $pdfZip -or -not $aiZip) {
        Write-Host "  全量版：未在 dist\plugins 找到全套插件包，自动构建中…" -ForegroundColor Cyan
        & (Join-Path $root "tools\publish-plugin.ps1") -Plugin all -NoManifest
        if ($LASTEXITCODE -ne 0) { throw "全量版自动构建插件失败（退出码 $LASTEXITCODE）" }
        $pdfZip = Get-ChildItem $pluginDist -Filter "inkteach-plugin-pdfium-*.zip" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
        $aiZip  = Get-ChildItem $pluginDist -Filter "inkteach-plugin-ai-*.zip"     | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    }
    $dstPlugins = Join-Path $outDir "plugins"
    foreach ($pair in @(@{ Id = "pdfium"; Zip = $pdfZip }, @{ Id = "ai"; Zip = $aiZip })) {
        if (-not $pair.Zip) { throw "全量版缺少 $($pair.Id) 插件包" }
        $targetDir = Join-Path $dstPlugins $pair.Id
        New-Item -ItemType Directory -Path $targetDir -Force | Out-Null
        Expand-Archive -Path $pair.Zip.FullName -DestinationPath $targetDir -Force
        Write-Host ("  全量版预置插件 plugins\{0}\ ← {1}（{2:N2} MB zip）" -f $pair.Id, $pair.Zip.Name, ($pair.Zip.Length / 1MB)) -ForegroundColor Green
    }
} elseif ($BundlePdfium) {
    $bundlePdfiumForPublish = $true
}

$pubArgs = @(
    "publish", $proj,
    "-c", "Release",
    "-r", "win-x64",
    "--self-contained", "true",
    "-p:PublishAsWinExe=true",
    "-p:DebugType=None",
    "-p:IncludeSelfTests=$(if ($IncludeSelfTests) { 'true' } else { 'false' })",
    "-p:BundlePdfium=$($bundlePdfiumForPublish.ToString().ToLower())",
    "-o", $outDir,
    "--nologo", "-v", "q"
)
if ($IncludeSelfTests) {
    Write-Host "  模式：包含自检代码（-IncludeSelfTests）" -ForegroundColor Yellow
} else {
    Write-Host "  模式：正式发布版（已剔除 SelfTests / DevTools）" -ForegroundColor Cyan
}
if ($SingleFile) {
    if ($useAot) { Write-Host "  （AOT 产物本身就是单文件，-SingleFile 忽略）" -ForegroundColor DarkGray }
    else { $pubArgs += @("-p:PublishSingleFile=true", "-p:EnableCompressionInSingleFile=true") }
}

# NativeAOT（2026-10-05 起**默认**）：需要 VS Build Tools 的 C++ 工作负载（MSVC 链接器）。
# 先做一次友好检查，免得报一行看不懂的 ILC 错误。装法与实测数据见
# 调研-启动内存与WPF对比.md 第九节。
if ($useAot) {
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    $vcPath = if (Test-Path $vswhere) {
        & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
    } else { "" }
    if (-not $vcPath) {
        throw "AOT 发布需要 VS 2022 Build Tools 的 C++ 工作负载（MSVC 链接器 + Windows SDK）。装法见 调研-启动内存与WPF对比.md 第九节。"
    }
    Write-Host "  AOT：使用 VC 工具链 $vcPath（Size 优先 + 零损元数据裁剪）" -ForegroundColor Cyan
    $pubArgs += @(
        "-p:PublishAot=true",
        "-p:OptimizationPreference=Size",
        "-p:EventSourceSupport=false",
        "-p:UseSystemResourceKeys=true",
        "-p:HttpActivityPropagationSupport=false",
        "-p:MetricsSupport=false",
        "-p:MetadataUpdaterSupport=false",
        "-p:DebuggerSupport=false"
    )
} else {
    Write-Host "  JIT 版（-Jit）：自包含发布（附带选项）" -ForegroundColor DarkGray
}

# PowerShell 5.1 会把原生程序写到 stderr 的**警告**当成错误（$ErrorActionPreference=Stop
# 下直接抛 NativeCommandError）——AOT 发布必带一条 SharpGen 的 IL2104 警告，必须放行；
# 真正的失败仍然用退出码判。
$eap = $ErrorActionPreference
$ErrorActionPreference = "Continue"
& dotnet @pubArgs
$code = $LASTEXITCODE
$ErrorActionPreference = $eap
if ($code -ne 0) { throw "dotnet publish 失败（退出码 $code）" }

# ---- 检查：发布出来那个 exe 真的是**GUI 子系统**吗（"不弹黑框"就靠它）----------------
#   PE 头里 Subsystem 字段：2 = GUI、3 = 控制台。它在 e_lfanew + 0x5C 处（2 字节）。
$exe = Join-Path $outDir "InkTeach.exe"
$fs = [System.IO.File]::OpenRead($exe)
try {
    $br = New-Object System.IO.BinaryReader($fs)
    $fs.Position = 0x3C
    $peOff = $br.ReadInt32()
    $fs.Position = $peOff + 0x5C
    $subsystem = $br.ReadUInt16()
} finally { $fs.Dispose() }
if ($subsystem -ne 2) { throw "发布出来的 exe 子系统是 $subsystem（期望 2 = GUI），双击会弹黑框" }
Write-Host "  exe 子系统 = GUI（双击不弹黑框）" -ForegroundColor Green

# NativeAOT 的**原生 .pdb**（约 41MB）不受 DebugType=None 控制、总是会生成。
# 它是调试符号，发布包里不要（老流程根本没有）：删掉，需要调试时用 bin 下的那份。
Get-ChildItem $outDir -Filter *.pdb -ErrorAction SilentlyContinue | Remove-Item -Force

# ---- PDFium（PDF 渲染的原生库）：ADR-006 Step 2 默认改为按需组件包，传 -BundlePdfium 时才随包打入 ----
$qrSrc = Join-Path $root "src\InkTeach\assets\qq-group-qr.png"
if (Test-Path $qrSrc) {
    $qrDst = Join-Path $outDir "assets"
    New-Item -ItemType Directory -Path $qrDst -Force | Out-Null
    Copy-Item $qrSrc (Join-Path $qrDst "qq-group-qr.png") -Force
} else {
    Write-Host "  [警告] 缺少反馈群二维码 assets\qq-group-qr.png（日志页的二维码会显示缺图）" -ForegroundColor Yellow
}
foreach ($icoName in @("InkTeach-Board.ico", "InkTeach-DocCam.ico")) {
    $icoSrc = Join-Path $root "src\InkTeach\assets\$icoName"
    if (Test-Path $icoSrc) {
        $icoDst = Join-Path $outDir "assets"
        New-Item -ItemType Directory -Path $icoDst -Force | Out-Null
        Copy-Item $icoSrc (Join-Path $icoDst $icoName) -Force
    } else {
        Write-Host "  [警告] 缺少桌面快捷图标 assets\$icoName（独立快捷方式会回退到主程序图标）" -ForegroundColor Yellow
    }
}
if ($isFull) {
    $pluginDist = Join-Path $root "dist\plugins"
    $pdfZip = Get-ChildItem $pluginDist -Filter "inkteach-plugin-pdfium-*.zip" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    $aiZip  = Get-ChildItem $pluginDist -Filter "inkteach-plugin-ai-*.zip"     -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $pdfZip -or -not $aiZip) {
        Write-Host "  全量版：未在 dist\plugins 找到全套插件包，自动构建中…" -ForegroundColor Cyan
        & (Join-Path $root "tools\publish-plugin.ps1") -Plugin all -NoManifest
        if ($LASTEXITCODE -ne 0) { throw "全量版自动构建插件失败（退出码 $LASTEXITCODE）" }
        $pdfZip = Get-ChildItem $pluginDist -Filter "inkteach-plugin-pdfium-*.zip" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
        $aiZip  = Get-ChildItem $pluginDist -Filter "inkteach-plugin-ai-*.zip"     | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    }
    $dstPlugins = Join-Path $outDir "plugins"
    foreach ($pair in @(@{ Id = "pdfium"; Zip = $pdfZip }, @{ Id = "ai"; Zip = $aiZip })) {
        if (-not $pair.Zip) { throw "全量版缺少 $($pair.Id) 插件包" }
        $targetDir = Join-Path $dstPlugins $pair.Id
        New-Item -ItemType Directory -Path $targetDir -Force | Out-Null
        Expand-Archive -Path $pair.Zip.FullName -DestinationPath $targetDir -Force
        Write-Host ("  全量版预置插件 plugins\{0}\ ← {1}（{2:N2} MB zip）" -f $pair.Id, $pair.Zip.Name, ($pair.Zip.Length / 1MB)) -ForegroundColor Green
    }
} elseif ($BundlePdfium) {
    $pdfiumSrc = Join-Path $root "vendor\pdfium-win-x64\bin\pdfium.dll"
    if (-not (Test-Path $pdfiumSrc)) {
        throw ("缺少 PDFium 原生库（PDF 批注要用）：`n  $pdfiumSrc`n" +
               "先跑：.\tools\fetch-pdfium.ps1   （从 bblanchon/pdfium-binaries 取，约 3.7MB 下载）")
    }
    Copy-Item $pdfiumSrc (Join-Path $outDir "pdfium.dll") -Force
    $licSrc = Join-Path $root "vendor\pdfium-win-x64\licenses"
    $licDst = Join-Path $outDir "pdfium-licenses"
    if (Test-Path $licSrc) {
        New-Item -ItemType Directory -Path $licDst -Force | Out-Null
        Copy-Item (Join-Path $licSrc "*") $licDst -Force
        $licRoot = Join-Path $root "vendor\pdfium-win-x64\LICENSE"
        if (Test-Path $licRoot) { Copy-Item $licRoot (Join-Path $licDst "pdfium-binaries-MIT.txt") -Force }
        $verFile = Join-Path $root "vendor\pdfium-win-x64\VERSION"
        if (Test-Path $verFile) { Copy-Item $verFile (Join-Path $licDst "pdfium-VERSION.txt") -Force }
    }
    Write-Host "  pdfium.dll 已放进发布包（$([Math]::Round((Get-Item $pdfiumSrc).Length / 1MB, 2)) MB）+ pdfium-licenses\" -ForegroundColor Green
} else {
    Write-Host "  PDF 组件：按需下载（不随主包捆绑 pdfium.dll；加 -BundlePdfium 可打包）" -ForegroundColor Cyan
}

# ---- 随手塞一份"怎么用"，省得拷过去之后没人知道怎么退出 ------------------------------
$readme = @"
InkTeach $pkgTag（win-x64$(if ($isTest) { "，测试版；内部版本号 $ver" } else { "" })）

怎么用：双击**和「使用说明」文件夹并排的 InkTeach.exe**（装了安装包的话，桌面/开始菜单的快捷方式就是它）。
它是一层透明的批注覆盖层，屏幕底部中间那条就是工具条。

几个最常用的：
  · 写一笔       —— 直接画（默认就是画笔）
  · 定格         —— Ctrl+Q：冻结当前屏幕当背景；再按一次取消，墨迹保留（文档/白板/放映也可用）
  · 让它"过手"   —— 点工具条上的「鼠标（穿透）」，鼠标就还给下面的 PPT / 软件
    （穿透 = **全让开**：批注 / 白板 / 文档的墨迹都会**暂时让开**，屏幕上只剩下面
      那层和我们的工具条，不会几层墨叠着分不清；退出穿透原样回来）
  · 退出         —— 点工具条的「更多」（最右那格）→「退出」

两块板（2026-10-16 起）：
  · **白板（Ctrl+B）是一块独立的板**：写在上面的墨会**自动留存**
    （写错清掉也能去「更多→墨迹→历史板书」找回）；
  · **桌面上的随手批注不保存**（退出即消失、也不进历史）——想留下的内容请写到白板上。

打开图片 / PDF 批注（2026-10-07 新）：
  · 「更多」→「墨迹」组 →「打开…」：图片**可以多选**（一次铺一叠）、PDF 一次一份；
    以前存的板书（.inkb）也从这里打开（会先自动备份当前板书）；
  · 「保存…」把整块板书存成图片（jpg / png，好发微信）或**板书文件（.inkb，以后能再打开）**；
  · 打开后纵向铺成一叠页：滚轮细滚着看，PageUp / PageDown 按页翻；
  · 批注照旧写在页面上（笔 / 荧光笔 / 橡皮 / 撤销……全都能用）；
  · 「关闭文档」把页收起来（批注留在画布上）；想换一份，直接再「打开…」即可。

打开 PPT 直接放映（2026-10-09 新）：
  · 同一个「打开…」里选 .pptx / .ppt / .ppsx —— 会调用本机已装的 PowerPoint/WPS
    直接进放映（不用再按 F5）；Esc 结束返回。
  · 放映时屏幕下方有控制条：翻页、点页码跳页、每页批注自动分开存；
  · 没装 PowerPoint / WPS 的机器会退回"普通打开"，自己按 F5 放映即可。

新版本：点「更多」→「检查更新」（会在后台查，按提示点第二下才开始下载，
下载完校验完自己换壳重启；也会自动从国内加速站取，连不上 GitHub 也能用）。

遇到问题要排查：点「更多」→「日志」——先**直接传到云端**给开发排查（成功后显示
  一个编号，报给开发即可）；没有网络 / 上传失败时，会**自动改成「存 zip」**，
  存 U 盘或发回来都行。日志里是运行信息（版本 / 系统 / 型号 / 键位表 / 状态切换），
  **不含板书内容**。9.9.0 起**匿名设备统计默认开启**：只上传安装 ID / 版本 / 界面语言 /
  Windows 国家地区 / 机型与性能，**不取 IP、不取省市**；首次只给一条提示，不弹模态框；
  欧盟/英国/瑞士默认关闭。可在「设置 → 关于 → 匿名设备统计」关闭，关闭即删除本机设备卡。
  日志上传仍是单独确认，不会因为设备统计开启就自动发日志。详见官网隐私说明或
  安装目录的 PRIVACY.md。

快捷键（默认键盘归批注层，直接按就行）：
  笔 Ctrl+P ／ 荧光笔 Ctrl+I ／ 激光笔 Ctrl+L ／ 橡皮 Ctrl+E ／ 选中 Ctrl+M
  ★ 已经是那个工具时，再按一次只有笔/荧光笔会换颜色（转圈）；
    橡皮（整笔擦／面积擦）和选中（矩形框／自由套索）的子类型在面板上带里选。
  ★ 穿透开着时这五个工具键不响应（先退出穿透再画）；面板上的工具格照常——
    点一格会顺手把穿透关掉，并切到点的那一个工具；**直接退出穿透会回到画笔**（9.3.2）。
  ★ 触摸模式（设置 → 书写 → 触摸模式）：手势（默认，双指/三指/长按可用）/ 单指（只写、无手势）。
  ★ 呼出盘 Ctrl+Alt+Shift+Q（全局）：按住不放 → 光标处出八扇面 → 划向要的工具/颜色 → 松手切换
    （正北是笔；上下左右＝笔/红/橡皮/荧光笔，四个角＝黑/蓝/框选/激光）。
    开着穿透也能按：选一个扇区就退出穿透并切到它；想继续用下面的程序就把鼠标松在盘心。
  撤销 Ctrl+Z ／ 重做 Ctrl+Y（也认 Ctrl+Shift+Z）／ 截图 Ctrl+Shift+A ／ 清空 Ctrl+Shift+C ／
  换粗细 Ctrl+6 ／ 白板开关 Ctrl+B
  白板翻上一屏/下一屏 PageUp / PageDown；**没选中对象时 ←→ 也是翻屏、↑↓ 滚画布**
  微调选中对象 方向键（Shift+方向 = 10 像素）；放大/缩小选中对象 Ctrl+= / Ctrl+-
  ★ 连续微调或缩放会合并成一步撤销：按住方向键试，松开后按一次 Ctrl+Z 就回退整段
全局热键（任何程序在前台都生效）：穿透 Ctrl+Alt+Shift+T ／ 退出 Ctrl+Alt+Shift+X ／
  呼出盘 Ctrl+Alt+Shift+Q
放映 PPT/WPS 时：Ctrl+P/I/L/E 同样有效（程序会自动把工具键临时升级为全局热键）；
  ←→ 翻页、↑↓ 滚画布（有选中对象时改成微调）。开穿透时这 8 个键让给 PPT/WPS 自己
  （原生翻页、Ctrl+P/E/L/Z 恢复），退出穿透立刻收回。

系统要求：Windows 10 / 11，64 位。**不需要装 .NET**（运行时已经打进来了）。

⚠ 组件说明：**10.5.3 起所有版本都是全量版**，PDF 引擎与 AI 组件已经随包预装（plugins\ 目录），
   不需要联网下载、也不需要导入离线包。右键打开方式：设置 → 常规 →「右键打开方式」
   可以把 InkTeach 加进 PDF / PPT 的右键菜单（不改变系统默认打开程序）。

数据在哪：设置和自动存档都在 %LOCALAPPDATA%\InkTeach\ 与 %APPDATA%\InkTeach\，
绿色版请解压到专用独立文件夹。不要把桌面、Downloads 或其他含有个人文件的目录整体删除。
如需迁移旧版，请先关闭旧程序，再手动安装或解压新版到新的独立目录；首次安全升级必须手动完成。

PPT 批注：需要这台机器装了 PowerPoint 或 WPS，放映时工具条会跟着翻页。
（没装也能正常批注，只是不联动。）
"@
# 使用说明放进子文件夹：绿色版解压后**根目录只有一个 InkTeach.exe**——
# 不用在文档堆里找哪个才是能运行的软件（用户 2026-10-05 反馈）。
$docDir = Join-Path $outDir "使用说明"
New-Item -ItemType Directory -Path $docDir -Force | Out-Null
Set-Content -Path (Join-Path $docDir "使用说明.txt") -Value $readme -Encoding UTF8

# 隐私说明随包带一份：首次同意弹窗和设置页都会指向它（2026-10-24）
$privacySrc = Join-Path $root "PRIVACY.md"
if (Test-Path $privacySrc) { Copy-Item $privacySrc (Join-Path $outDir "PRIVACY.md") -Force }

# 许可与第三方声明随包带（2026-11-11 闭源起：LICENSE 必须随二进制分发）
$licenseSrc = Join-Path $root "LICENSE"
if (Test-Path $licenseSrc) { Copy-Item $licenseSrc (Join-Path $outDir "LICENSE.txt") -Force }
$noticesSrc = Join-Path $root "src\InkEngine\THIRD-PARTY-NOTICES.md"
if (Test-Path $noticesSrc) { Copy-Item $noticesSrc (Join-Path $outDir "THIRD-PARTY-NOTICES.md") -Force }

# 发布文件清单：绿色版和安装版共用，后续更新只替换仍与旧清单相符的文件。
if (Test-Path -LiteralPath (Join-Path $outDir 'InkTeach-data')) {
    throw "发布目录出现用户数据，停止打包：$outDir"
}
$ownershipPath = Join-Path $outDir "assets\inkteach-files.sha256"
$payloadRoot = [IO.Path]::GetFullPath($outDir).TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar
$ownership = @(Get-ChildItem -LiteralPath $outDir -Recurse -File |
    Where-Object { $_.FullName -ne $ownershipPath } | Sort-Object FullName |
    ForEach-Object {
        $relative = $_.FullName.Substring($payloadRoot.Length).Replace('\','/')
        $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
        "$hash`t$relative"
    })
if (-not ($ownership -match "`tInkTeach.exe$")) { throw "所有权清单缺少 InkTeach.exe" }
[IO.File]::WriteAllLines($ownershipPath, [string[]]$ownership, (New-Object Text.UTF8Encoding($true)))

# ---- 压 zip ---------------------------------------------------------------------------
$zip = Join-Path $root "dist\$name.zip"
if (-not $NoZip) {
    if (Test-Path $zip) { Remove-Item $zip -Force }
    # **不用 Compress-Archive**（Windows PowerShell 5.1 版本会把 zip 条目名写成反斜杠
    # `assets\xxx`，旧换壳脚本的安全路径校验只认 '/'，11.0.3→11.0.4 因此全部更新失败）。
    # 这里用 ZipArchive 手动压，条目名显式用正斜杠，并保留失败重试。
    Add-Type -AssemblyName System.IO.Compression -ErrorAction Stop
    Add-Type -AssemblyName System.IO.Compression.FileSystem -ErrorAction Stop
    $zipped = $false
    for ($try = 1; $try -le 3 -and -not $zipped; $try++) {
        try {
            if (Test-Path $zip) { Remove-Item $zip -Force }
            $archive = [IO.Compression.ZipFile]::Open($zip, [IO.Compression.ZipArchiveMode]::Create)
            try {
                $files = @(Get-ChildItem -LiteralPath $outDir -Recurse -File | Sort-Object FullName)
                foreach ($f in $files) {
                    $rel = $f.FullName.Substring($payloadRoot.Length).Replace('\','/')
                    $entry = $archive.CreateEntry($rel, [IO.Compression.CompressionLevel]::Optimal)
                    $in = [IO.File]::OpenRead($f.FullName)
                    try {
                        $out = $entry.Open()
                        try { $in.CopyTo($out) } finally { $out.Dispose() }
                    } finally { $in.Dispose() }
                }
            } finally { $archive.Dispose() }
            $zipped = $true
        } catch {
            if ($try -ge 3) { throw }
            Write-Host ("  压包失败（第 $try 次：$($_.Exception.Message)），3 秒后重试…") -ForegroundColor Yellow
            Start-Sleep -Seconds 3
        }
    }
}

# ---- 安装包（Inno Setup；没装 Inno 就跳过——发布绿色版不受影响）---------------------------
#
#  为什么是"每用户安装"（PrivilegesRequired=lowest）：不弹 UAC，而且 App 能写自己的
#  目录 → "下载 → 换壳 → 重启"的自动更新在安装版上**照样能用**（装到 Program Files
#  就得每次更新弹 UAC）。细节见 installer\InkTeach.iss 的注释。
$setupBase = "InkTeach-Setup-$pkgTag$editionSuffix"
$setup = Join-Path $root "dist\$setupBase.exe"
if ($NoSetup) {
    Write-Host $(if ($isTest) { "  （测试版：跳过安装包）" } else { "  （-NoSetup：跳过安装包）" }) -ForegroundColor DarkGray
} else {
    $iscc = @(
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
        'C:\Program Files (x86)\Inno Setup 6\ISCC.exe',
        'C:\Program Files\Inno Setup 6\ISCC.exe'
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $iscc) {
        Write-Host "  （没找到 Inno Setup 的 ISCC.exe：跳过安装包。装 Inno Setup 6 即可，见 README「安装」）" -ForegroundColor DarkGray
    } else {
        $iss = Join-Path $root 'installer\InkTeach.iss'
        & $iscc "/DAppVersion=$ver" "/DPayloadDir=$outDir" "/DOutDir=$(Join-Path $root 'dist')" "/DOutputBaseName=$setupBase" $iss | Out-Null
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path $setup)) { throw "Inno Setup 编译失败（退出码 $LASTEXITCODE）" }
        Write-Host ("  安装包 dist\{0}（{1:N1} MB）" -f (Split-Path $setup -Leaf), ((Get-Item $setup).Length / 1MB)) -ForegroundColor Green
    }
}

# ---- 固定名副本（官网"永不失效"的免登录直链用）--------------------------------------
#
#  官网按钮用的是 **固定文件名** 的直链，这样每次发版网页不用改：
#    https://github.com/XueRenYi0/InkTeach/releases/latest/download/InkTeach-Setup.exe
#    https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/download/latest/InkTeach-Setup.exe
#  （`latest` 是 GitHub / GitCode 都支持的"最新发行版"别名；实测匿名 GET 可下、不要登录。）
#  上传发行版附件时把这两个固定名文件也带上（tools\release.ps1 已经带）：
#    · GitCode：tools\gitcode-release.ps1 已自动带上；
#    · GitHub：`gh release upload <tag> dist\InkTeach-Setup.exe dist\InkTeach-win-x64.zip update.json`
$stableZip = Join-Path $root "dist\InkTeach-win-x64.zip"
$stableSetup = Join-Path $root "dist\InkTeach-Setup.exe"
# 10.5.3 起主包就是全量包。旧“全量版”直链（官网历史按钮、论坛旧贴）继续可用：
# 同一份全量包再留两个别名，不让老链接 404。
$legacyFullZip = Join-Path $root "dist\InkTeach-full-win-x64.zip"
$legacyFullSetup = Join-Path $root "dist\InkTeach-Full-Setup.exe"
if ($isTest) {
    Write-Host "  （测试版：不写固定名副本）" -ForegroundColor DarkGray
} elseif (-not $isFull) {
    Write-Host "  （Slim 为内部兼容分支：不写固定名副本，避免覆盖正式全量包）" -ForegroundColor DarkGray
} else {
    if (Test-Path $zip) {
        Copy-Item $zip $stableZip   -Force
        Copy-Item $zip $legacyFullZip -Force
    }
    if (Test-Path $setup) {
        Copy-Item $setup $stableSetup   -Force
        Copy-Item $setup $legacyFullSetup -Force
    }
}
if (-not $isTest -and $isFull) {
    if (Test-Path $stableZip)   { Write-Host "  固定名副本 $(Split-Path $stableZip -Leaf)（官网直链用）" -ForegroundColor DarkGray }
    if (Test-Path $stableSetup) { Write-Host "  固定名副本 $(Split-Path $stableSetup -Leaf)（官网直链用）" -ForegroundColor DarkGray }
}

# ---- update.json（自动更新的清单；配了更新源才生成）--------------------------------------
#
# 这一份要**和 zip 一起挂到 GitHub Release 的附件里**。App 端只认一个恒定地址：
#     <更新源>/update.json
# 其中更新源 = `https://github.com/<账号>/<仓库>/releases/latest/download`
# （每个 release 都挂这三个附件：update.json + zip（以后再加 setup.exe））。
#
# 没配就**不发**（并把上一次留下的删掉）——"没配更新源"在 App 里是正常状态。
$json = Join-Path $root "dist\update.json"
if ($isTest) {
    # 测试版**绝不碰更新清单**：线上清单是给所有用户看的，测试包的哈希写进去会广播错。
    Write-Host "  （测试版：跳过 update.json / 仓库根清单）" -ForegroundColor DarkGray
}
elseif (-not $isFull) {
    # Slim 只剩内部/历史兼容用途：正式清单必须指向全量包，别让 Slim 的哈希覆盖它。
    Write-Host "  （Slim 为内部兼容分支：跳过 update.json / 仓库根清单）" -ForegroundColor DarkGray
}
elseif (-not $updateBase) {
    if (Test-Path $json) { Remove-Item $json -Force }
    $why = if ($NoZip) { "用了 -NoZip，没有 zip 可算 sha256" } else { "没配更新源" }
    Write-Host "  （$why：跳过 update.json；配法见 README「自动更新」）" -ForegroundColor DarkGray
}
elseif ($NoZip) {
    Write-Host "  （-NoZip 时无法算 zip 的 sha256：跳过 update.json）" -ForegroundColor DarkGray
}
else {
    $hash = Get-Sha256 $zip
    $base = $updateBase.TrimEnd('/')
    # 更新源既可以是网址（https://…），也可以是局域网共享 / 本地目录（\\服务器\共享、D:\…）。
    # 后者是教室环境最稳的一条路（这台机器实测连不上 github.com，见 README「自动更新」）。
    $url = if ($base -match '^[a-zA-Z][a-zA-Z0-9+.-]*://') { "$base/$name.zip" }
           else { Join-Path $base "$name.zip" }
    # 国内直链（Gitee 发行版附件）：格式与 GitHub 同款，发布时即可推算，无需先上传。
    $cn = if ($mirrorReleaseBase) { "$($mirrorReleaseBase.TrimEnd('/'))/v$ver/$name.zip" } else { "" }
    # ---- 稳定版指针（2026-12-21）：默认更新通道落后最新版一版 ------------------------------
    # 正常用户后台只提示 stable*（上一版）；主动点「检查更新」才走 version（本次最新版）。
    # 稳定版信息 = 仓库根 update.json 上一次发布那份（网址按 tag 精确指向，不重新打包）；
    # 同版本重跑时保留上次写好的 stable*，保证发布脚本可重复执行。
    $stableVer = ""; $stableUrl = ""; $stableCn = ""; $stableSha = ""; $stableNotes = ""
    $rootManifestOld = Join-Path $root "update.json"
    if (Test-Path $rootManifestOld) {
        try {
            $prevRaw = [System.IO.File]::ReadAllText($rootManifestOld, [System.Text.Encoding]::UTF8)
            $prev = $prevRaw | ConvertFrom-Json
            if ($prev.version -and ([string]$prev.version).Trim() -eq $ver) {
                $stableVer = [string]$prev.stableVersion
                $stableUrl = [string]$prev.stableUrl
                $stableCn = [string]$prev.stableCn
                $stableSha = [string]$prev.stableSha256
                $stableNotes = [string]$prev.stableNotes
            } elseif ($prev.version) {
                $stableVer = ([string]$prev.version).Trim()
                $stableUrl = [string]$prev.url
                $stableCn = [string]$prev.cn
                $stableSha = [string]$prev.sha256
                $stableNotes = [string]$prev.notes
            }
        }
        catch {
            Write-Host "  ⚠ 读取旧 update.json 失败，stable* 字段本次留空：$($_.Exception.Message)" -ForegroundColor Yellow
        }
    }
    if ($StableLatest) {
        # 紧急：稳定通道直接指向本次版本（跳过落后一版）；下一版发布时会自然把本次版本当上一版。
        $stableVer = $ver
        $stableUrl = $url
        $stableCn = $cn
        $stableSha = $hash
        $stableNotes = ""
    }
    $body = @"
{
  "version": "$ver",
  "url": "$url",
  "cn": "$cn",
  "sha256": "$hash",
  "notes": "",
  "minVersion": "",
  "stableVersion": "$stableVer",
  "stableUrl": "$stableUrl",
  "stableCn": "$stableCn",
  "stableSha256": "$stableSha",
  "stableNotes": "$stableNotes"
}
"@
    Set-Content -Path $json -Value $body -Encoding UTF8
    if ($stableVer) { Write-Host "  稳定版指针：$stableVer（默认更新通道，落后最新版一版）" -ForegroundColor Green }
    if ($cn) {
        # 镜像清单留档（App 实际用的是 GitHub 清单里的 "cn" 字段；这份给人核对/兜底用）。
        $mirrorJson = Join-Path $root "dist\update-mirror.json"
        $mirrorStableUrl = if ($stableCn) { $stableCn } else { $stableUrl }
        $mirrorBody = @"
{
  "version": "$ver",
  "url": "$cn",
  "sha256": "$hash",
  "notes": "",
  "minVersion": "",
  "stableVersion": "$stableVer",
  "stableUrl": "$mirrorStableUrl",
  "stableSha256": "$stableSha",
  "stableNotes": "$stableNotes"
}
"@
        Set-Content -Path $mirrorJson -Value $mirrorBody -Encoding UTF8
        Write-Host "  镜像清单 dist\update-mirror.json（$cn）" -ForegroundColor Green
    }
    # **再往仓库根目录写一份**：App 的默认更新源取的是
    #   https://raw.githubusercontent.com/<账号>/<仓库>/main/update.json
    # 为什么不用 release 附件当清单：附件走 CDN，刚发新版时"附件已换、取回来还是旧的"
    #（2026-09-29 实测），而更新检查最需要立刻看到新版。zip 仍旧放 release 附件。
    # ⚠ 发新版时**这两件事都要做**：把这份 update.json 提交推送，再把 zip 传成 release 附件。
    # ⚠ **演练请加 -NoManifest**（否则这份线上清单会被写成"还没发布的 zip"的哈希）。
    if ($NoManifest) {
        Write-Host "  （-NoManifest：只写 dist\update.json，仓库根那份不动——演练用）" -ForegroundColor DarkGray
    } else {
        $rootJson = Join-Path $root "update.json"
        Set-Content -Path $rootJson -Value $body -Encoding UTF8
        # 让 jsDelivr（国内清单源之一）立刻刷新缓存；失败不影响发布。
        # 2026-11-17：清单在**原仓库**，三条 jsDelivr 源都要刷（它们是同一份文件的三个域名）。
        try { curl.exe -s -o NUL --max-time 20 "https://purge.jsdelivr.net/gh/XueRenYi0/InkTeach@main/update.json" | Out-Null } catch { }
        Write-Host "  自动更新清单 dist\update.json ＋ 仓库根 update.json（sha256 $($hash.Substring(0,12))…）" -ForegroundColor Green
        Write-Host "  ⚠ 发新版：一条命令 `.\tools\release.ps1 -Notes dist\release-notes-$ver.md`（提交清单/推送/tag/Release/GitCode/过渡清单全包）" -ForegroundColor Yellow
    }
    if ($mirrorReleaseBase) {
        Write-Host "  ⚠ 国内镜像：跑 tools\gitcode-release.ps1 -Version $ver（推源码/标签、建 GitCode 发行版、传附件）" -ForegroundColor Yellow
    }
}

# ---- 结构断言（2026-12-08 加）--------------------------------------------
# 发布包最终目录必须干净。这条断言是为了防住真实发生过的问题：
#   · `plugins\plugins\` 这种重复层级（曾让 pdfium.dll 在包里放两份、白占 14.6MB）
#   · dist 根堆了 24 份 doc-audit-*.md 从没清理
#   · 测试产物 / 临时文件混进发布包
function Assert-PackageLayout([string]$dir, [string]$label) {
    $problems = @()

    # 1) 不该出现的重复插件层级
    $dupPlugins = Join-Path $dir 'plugins\plugins'
    if (Test-Path $dupPlugins) {
        $problems += "存在重复插件目录 plugins\plugins\（会让插件放两份）"
    }

    # 2) 同一个文件名出现多次且大小相同（判重复大文件）
    #    ⚠ 独立编辑器 editor\ 与 ai 插件各自带 libSkiaSharp.dll，版本/大小不同，不算重复；
    #    因此按「文件名 + 大小」分组（与注释原意一致）。
    $dupFiles = Get-ChildItem $dir -Recurse -File |
        Where-Object { $_.Length -gt 1MB } |
        Group-Object { $_.Name + '|' + $_.Length } |
        Where-Object { $_.Count -gt 1 }
    foreach ($g in $dupFiles) {
        $f0 = $g.Group[0]
        $problems += "大文件重复：$($f0.Name) × $($g.Count)（$([Math]::Round($f0.Length/1MB,1)) MB each）"
    }

    # 3) 测试 / 开发残留
    foreach ($bad in 'SelfTests', 'DevTools') {
        if (Get-ChildItem $dir -Recurse -Directory -Filter $bad -ErrorAction SilentlyContinue) {
            $problems += "包含测试/开发目录：$bad"
        }
    }
    $leftovers = Get-ChildItem $dir -File | Where-Object { $_.Name -match 'doc-audit|\.pdb$|\.mangled' }
    foreach ($f in $leftovers) { $problems += "不该进包的文件：$($f.Name)" }

    if ($problems.Count -gt 0) {
        Write-Host "  ✗ 结构断言失败（$label）" -ForegroundColor Red
        $problems | ForEach-Object { Write-Host "      - $_" -ForegroundColor Red }
        return $false
    }
    Write-Host "  ✓ 结构断言通过（$label）" -ForegroundColor Green
    return $true
}

$layoutOk = Assert-PackageLayout $outDir $(if ($isFull) { "全量版" } else { "精简版" })
if (-not $layoutOk -and -not $SkipChecks) {
    throw "发布包结构断言失败。按发布纪律：不许发布带结构问题的包（演练可加 -SkipChecks）。"
}

$files = (Get-ChildItem $outDir -Recurse -File)
$mb = [math]::Round(($files | Measure-Object -Property Length -Sum).Sum / 1MB, 1)

# ---- 性能门禁（最高原则 3，2026-12-08）------------------------------------
# 打包完成后**必须**跑一次性能测试，FAIL 直接中止发布。
# 为什么放在这里而不是 check-all：check-all 是静态检查（15 秒、无 GUI），
# 性能测试要启动真程序 + 驱动出帧（约 30 秒），且必须针对**刚打好的包**跑。
# 用法：
#   · 正式发布（不带 -Label）：跑，FAIL 中止；
#   · 演练 / 测试版（带 -Label）或传 -SkipChecks：跳过，只提示。
$perfGate = Join-Path $PSScriptRoot 'tools\perf-gate.ps1'
$isFormalRelease = [string]::IsNullOrWhiteSpace($Label)
if ($SkipChecks) {
    Write-Host ""
    Write-Host "  （-SkipChecks：跳过性能门禁）" -ForegroundColor DarkGray
} elseif (-not $isFormalRelease) {
    Write-Host ""
    Write-Host "  （测试版：跳过性能门禁；正式发布会自动跑）" -ForegroundColor DarkGray
} elseif (Test-Path $perfGate) {
    # ---- 门禁包（2026-12-10 修）----------------------------------------------------
    #
    # 正式包按 ADR-006 剔除了 SelfTests / DevTools，`--photongate` / `--latbench`
    # 这些入口在正式包里**根本不存在**——以前门禁直接跑 $outDir\InkTeach.exe，
    # 进程会当成普通启动一直跑，脚本只能等到超时（10.3.0 发版前实测到）。
    #
    # 现在：正式发布时按同一份工程 / 同一套参数再打一个**带自检代码的临时 AOT 包**，
    # 门禁只跑它；正式包仍然是干净的。门禁包留在 dist\InkTeach-gate-...，
    # 发版后还可以拿它跑真笔 `--penlive` / 复跑延迟门禁。
    $gateExe = Join-Path $outDir 'InkTeach.exe'
    if (-not $IncludeSelfTests) {
        $gateDir = Join-Path $root "dist\InkTeach-gate$editionSuffix-win-x64"
        if (Test-Path $gateDir) {
            Remove-Item -LiteralPath $gateDir -Recurse -Force -ErrorAction SilentlyContinue
        }
        New-Item -ItemType Directory -Path $gateDir -Force | Out-Null

        # 上一轮若是 false、这一轮 true，增量编译可能复用旧 IL；清掉 InkTeach 的
        # obj/bin 强制按 IncludeSelfTests=true 重编（依赖库不用清）。
        # 先关掉 build server：否则刚 publish 完的文件句柄可能让 Remove-Item 删不干净。
        & dotnet build-server shutdown 2>&1 | Out-Null
        $projDir = Split-Path $proj -Parent
        foreach ($d in 'obj', 'bin') {
            $p = Join-Path $projDir $d
            if (Test-Path $p) { Remove-Item -LiteralPath $p -Recurse -Force }
        }

        $gateArgs = @($pubArgs)
        for ($i = 0; $i -lt $gateArgs.Count; $i++) {
            if ($gateArgs[$i] -like '-p:IncludeSelfTests=*') {
                $gateArgs[$i] = '-p:IncludeSelfTests=true'
            } elseif ($gateArgs[$i] -eq '-o' -and $i + 1 -lt $gateArgs.Count) {
                $gateArgs[$i + 1] = $gateDir
                $i++
            }
        }

        Write-Host ""
        Write-Host "=== 构建发布门禁包（带自检代码，仅用于跑门禁）===" -ForegroundColor Cyan
        $eapGate = $ErrorActionPreference
        $ErrorActionPreference = "Continue"
        & dotnet @gateArgs
        $gateCode = $LASTEXITCODE
        $ErrorActionPreference = $eapGate
        if ($gateCode -ne 0) { throw "门禁包 dotnet publish 失败（退出码 $gateCode）" }
        $gateExe = Join-Path $gateDir 'InkTeach.exe'
        if (-not (Test-Path $gateExe)) { throw "门禁包没有生成 InkTeach.exe：$gateExe" }
        Get-ChildItem $gateDir -Filter *.pdb -ErrorAction SilentlyContinue | Remove-Item -Force
        Write-Host "  门禁包：$gateExe" -ForegroundColor DarkGray
    }

    Write-Host ""
    Write-Host "=== 性能门禁（发布前必跑，最高原则 3）===" -ForegroundColor Cyan

    # 门禁包本身不带 plugins\：把**刚发布的全量包**里那份真实插件复制进去，
    # 否则 perf-gate 只能测裸 exe（10.2.0 那类卡顿只在有 pdfium.dll 时复现）。
    $gateRoot = Split-Path $gateExe -Parent
    $gatePlugins = Join-Path $gateRoot 'plugins'
    $publishedPlugins = Join-Path $outDir 'plugins'
    if ($isFull -and (Test-Path $publishedPlugins) -and -not (Test-Path $gatePlugins)) {
        Copy-Item $publishedPlugins $gatePlugins -Recurse -Force
        Write-Host "  门禁包已带真实 plugins\（pdfium + ai）" -ForegroundColor DarkGray
    }

    # 自动读上一版的记录均值当基线（2026-12-08 补）。
    #   ⚠ 以前这里**没传 -Baseline**，于是门禁实际只查绝对阈值（8ms / 20ms）。
    #   绝对阈值只挡得住"卡成幻灯片"，挡不住"每版慢 20%"这种温水煮青蛙——
    #   而"相对劣化 > 1.5 倍"才是最高原则 0.3 里**唯一跨机器可比**的主判据。
    $baselineVal = 0
    $perfDir = Join-Path $root '记录归档\发版与性能\perf'
    if (Test-Path $perfDir) {
        # 排除**当前版本**自己的记录：发版当天往往已经先跑过一次 perf-gate 并存档，
        # 拿它当基线等于自己跟自己比（10.3.0 发版前实测到）。取上一版/更早的记录。
        $prevPerf = Get-ChildItem $perfDir -Filter 'perf-*.md' -File -ErrorAction SilentlyContinue |
                    Where-Object { $_.Name -notlike "perf-$ver-*" } |
                    Sort-Object LastWriteTime -Descending | Select-Object -First 1
        if ($prevPerf) {
            # 从上一版的记录里抓「记录 ... x.xx ms」。各版格式不完全统一
            # （有的写"记录 平均 0.85ms"、有的写"记录 **0.85ms**"），所以正则放宽：
            # 取"记录"之后同一行里第一个带 ms 的数字。
            $m = Select-String -Path $prevPerf.FullName -Pattern '记录[^0-9\r\n]*([0-9]+\.[0-9]+)\s*ms' |
                 Where-Object { $_.Line -notmatch '基线|对比' } |
                 Select-Object -First 1
            if ($m) {
                $baselineVal = [double]$m.Matches[0].Groups[1].Value
                Write-Host ("  基线：{0}（记录 {1:F2}ms）" -f $prevPerf.Name, $baselineVal) -ForegroundColor DarkGray
            }
        }
    }
    if ($baselineVal -le 0) {
        Write-Host "  ⚠ 没找到上一版性能记录，本次只做绝对阈值检查（相对劣化判据缺失）" -ForegroundColor Yellow
    }

    if ($baselineVal -gt 0) {
        & powershell -NoProfile -ExecutionPolicy Bypass -File $perfGate -Exe $gateExe -Seconds 30 -Baseline $baselineVal
    } else {
        & powershell -NoProfile -ExecutionPolicy Bypass -File $perfGate -Exe $gateExe -Seconds 30
    }
    $gateCode = $LASTEXITCODE
    if ($gateCode -ne 0) {
        throw "性能门禁未通过（perf-gate exit=$gateCode）。按最高原则 0.3，不许发布。"
    }
    Write-Host "  性能门禁：PASS" -ForegroundColor Green

    # ---- 上屏延迟门禁（2026-12-08 新增，用户要求"发版时测书写末笔延迟"）----
    #
    # 为什么单独一条：perf-gate 量的是「记录 / 总帧」，是**渲染耗时**；
    # 它绿不代表"笔尖下去，墨什么时候出来"就快——中间还隔着 Present 与上屏排队。
    # 这一条跑 `--photongate`：自己改白板颜色 → 另一个线程 GDI 读屏幕上那个点，
    # 量「Present 返回 → 屏幕真的变色」。**不需要任何合成输入**，无人值守可跑。
    #
    # ⚠ 判据是「不超过 3 个刷新周期」，含 1~2 个周期是正常管线。它抓的是
    #   "呈现方式/交换链改坏了"这类回归（正常改代码不会动这一段）。
    Write-Host ""
    Write-Host "=== 上屏延迟门禁（Present 返回 → 屏幕变色）===" -ForegroundColor Cyan
    $photonOut = & $gateExe --photongate 2>&1
    $photonCode = $LASTEXITCODE
    $photonLine = $photonOut | Select-String -Pattern '^photongate:' | Select-Object -Last 1
    if ($photonLine) { Write-Host ("  " + $photonLine.Line.Trim()) -ForegroundColor DarkGray }
    if ($photonCode -ne 0) {
        # 退出码 1 = 超过 3 个刷新周期。抓不到屏幕（SKIP）时程序返回 0，不在这里拦。
        $photonOut | Select-Object -Last 12 | ForEach-Object { Write-Host ("  " + $_) }
        throw "上屏延迟门禁未通过（photongate exit=$photonCode）。按最高原则 0.3，不许发布。"
    }
    Write-Host "  上屏延迟门禁：PASS" -ForegroundColor Green

    # ---- 书写延迟门禁（2026-12-08 新增，用户要求"发版时测书写末笔延迟"）----
    #
    # 跑 `tools/latency-gate.ps1`（内部用 Start-Process 起 `--latbench`，约 26 秒）：
    #   · 注入 140Hz 合成指针，量「笔尖采样 → Present 返回」的分位数；
    #   · 再跑 photon 探针量「Present → 屏幕亮」；
    #   · 判据：必须采到 ≥100 条样本（0 样本 = 无效，不是"很快"）。
    #
    # ⚠ **必须用 Start-Process**：覆盖层的注入输入依赖前台/焦点状态，
    #   直接在交互式 shell 前台跑会得到"0 样本"（2026-12-08 实测踩到，
    #   一度误判成"合成输入不可用"）。脚本里已经处理好了。
    $latencyGate = Join-Path $root 'tools\latency-gate.ps1'
    if (Test-Path $latencyGate) {
        Write-Host ""
        Write-Host "=== 书写延迟门禁（笔尖采样 → Present / 上屏）===" -ForegroundColor Cyan
        & powershell -NoProfile -ExecutionPolicy Bypass -File $latencyGate -Exe $gateExe
        if ($LASTEXITCODE -ne 0) {
            throw "书写延迟门禁未通过（latency-gate exit=$LASTEXITCODE）。按最高原则 0.3，不许发布。"
        }
    } else {
        Write-Host "  ⚠ 找不到 tools\latency-gate.ps1，跳过书写延迟门禁" -ForegroundColor Yellow
    }
} else {
    Write-Host ""
    Write-Host "  ⚠ 找不到 tools\perf-gate.ps1，跳过性能门禁（这违反最高原则 0.3）" -ForegroundColor Yellow
}

Write-Host ""
Write-Host "完成：" -ForegroundColor Green
Write-Host "  目录 $outDir（$($files.Count) 个文件，$mb MB）"
if (-not $NoZip) { Write-Host "  压缩包 $zip（$([math]::Round((Get-Item $zip).Length / 1MB, 1)) MB）" }
if (-not $NoSetup -and (Test-Path $setup)) { Write-Host ("  安装包 $setup（{0:N1} MB）" -f ((Get-Item $setup).Length / 1MB)) }
