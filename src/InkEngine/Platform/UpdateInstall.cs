// [职责] 安全更新：发布文件所有权、下载隔离、逐文件事务与回滚脚本。
// [测试] --updatetest
using System.Text.RegularExpressions;

namespace InkEngine;

internal static class UpdateInstall
{
    internal const string ManifestPath = "assets/inkteach-files.sha256";

    internal static bool ValidVersion(string version) =>
        version != null && version.Length <= 32 && Regex.IsMatch(version, @"\A[0-9]+(?:\.[0-9]+){1,3}\z");

    // 拒绝联接点、符号链接及其他重解析点，包括尚未生成的文件的所有父目录。
    internal static void EnsurePlainPath(string path)
    {
        string current = Path.GetFullPath(path);
        while (current != null)
        {
            try
            {
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("更新路径含重解析点：" + current);
            }
            catch (FileNotFoundException) { /* 路径尚未创建，继续检查父目录。 */ }
            catch (DirectoryNotFoundException) { /* 路径尚未创建，继续检查父目录。 */ }
            current = Path.GetDirectoryName(current);
        }
    }

    internal static bool HasOwnership(string exe)
    {
        try
        {
            var dir = Path.GetDirectoryName(exe);
            var manifest = Path.Combine(dir, ManifestPath);
            EnsurePlainPath(exe);
            EnsurePlainPath(manifest);
            return string.Equals(Path.GetFileName(exe), "InkTeach.exe", StringComparison.OrdinalIgnoreCase)
                   && File.Exists(manifest);
        }
        catch { return false; }
    }

    internal static string NewDownloadDirectory(string versionDir)
    {
        EnsurePlainPath(versionDir);
        string path = Path.Combine(versionDir, "run-" + Guid.NewGuid().ToString("N"));
        EnsurePlainPath(path);
        if (Directory.Exists(path) || File.Exists(path)) throw new IOException("更新目录已存在");
        Directory.CreateDirectory(path);
        EnsurePlainPath(path);
        return path;
    }

    // Windows PowerShell 5.1；源文本保持 ASCII，文件清单使用 UTF-8。
    // 事务目录只创建，不自动删除。失败回滚按哈希确认新文件后移动，保留全部现场。
    internal const string Script = """
        param(
          [int]$AppPid = 0,
          [Parameter(Mandatory=$true)][string]$AppDir,
          [string]$Zip = '',
          [Parameter(Mandatory=$true)][string]$Exe,
          [string]$ExpectedSha = '',
          [string]$DonePath = '',
          [string]$RecoverTransaction = '',
          [switch]$NoRestart,
          [int]$TestFailAfter = 0
        )
        $ErrorActionPreference = 'Stop'
        $manifestName = 'assets/inkteach-files.sha256'
        $transactionsName = 'assets/.inkteach-updates'
        $log = Join-Path (Split-Path -Parent $PSCommandPath) 'swap.log'
        function Log($m) {
            try { Plain $log; Add-Content -LiteralPath $log -Value ((Get-Date -Format 'o') + ' ' + $m) } catch { # Logging failure must not mask the update result.
            }
            [Console]::WriteLine($m)
        }
        function Plain([string]$p) {
            $p = [IO.Path]::GetFullPath($p)
            while ($p) {
                try {
                    $attr = [IO.File]::GetAttributes($p)
                    if ($attr -band [IO.FileAttributes]::ReparsePoint) { throw "Reparse point: $p" }
                } catch [IO.FileNotFoundException] {} catch [IO.DirectoryNotFoundException] {}
                $p = [IO.Path]::GetDirectoryName($p)
            }
        }
        function Exists([string]$p) {
            Plain $p
            return [IO.File]::Exists($p) -or [IO.Directory]::Exists($p)
        }
        function Relative([string]$name) {
            if ($name) { $name = $name.Replace('\','/') }
            if (!$name -or $name.Length -gt 220 -or $name -match '[:\x00-\x1f<>""|?*]' -or $name.StartsWith('/')) {
                throw "Invalid relative path: $name"
            }
            foreach ($part in $name.Split('/')) {
                if (!$part -or $part -eq '.' -or $part -eq '..' -or $part.EndsWith('.') -or $part.EndsWith(' ') -or
                    $part -match '^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9]|COM[\u00b9\u00b2\u00b3]|LPT[\u00b9\u00b2\u00b3])(?:\.|$)') {
                    throw "Invalid path component: $name"
                }
            }
            if ($name -ieq $transactionsName -or $name.StartsWith($transactionsName + '/', [StringComparison]::OrdinalIgnoreCase)) {
                throw "Reserved update directory: $name"
            }
            return $name
        }
        function Under([string]$root, [string]$name) {
            $name = Relative $name
            $prefix = [IO.Path]::GetFullPath($root).TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar
            $p = [IO.Path]::GetFullPath([IO.Path]::Combine($prefix, $name.Replace('/', [IO.Path]::DirectorySeparatorChar)))
            if (!$p.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) { throw "Path escapes root: $name" }
            Plain $p
            return $p
        }
        function Hash([string]$p) {
            Plain $p
            if (![IO.File]::Exists($p)) { throw "File missing: $p" }
            return (Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash
        }
        function ReadManifest([string]$p) {
            Plain $p
            if (![IO.File]::Exists($p) -or (Get-Item -LiteralPath $p).Length -gt 2097152) { throw 'Missing/oversize ownership manifest' }
            $map = @{}
            foreach ($line in [IO.File]::ReadAllLines($p, [Text.Encoding]::UTF8)) {
                $pair = $line.Split([char]9)
                if ($pair.Count -ne 2 -or $pair[0] -notmatch '^[0-9a-fA-F]{64}$') { throw 'Invalid ownership manifest' }
                $name = Relative $pair[1]
                if ($name -ieq $manifestName -or $map.ContainsKey($name)) { throw "Duplicate manifest entry: $name" }
                $map.Add($name, $pair[0])
            }
            if (!$map.ContainsKey('InkTeach.exe')) { throw 'Manifest lacks InkTeach.exe' }
            return $map
        }
        function IsPlugin([string]$name) {
            return $name.StartsWith('plugins/', [StringComparison]::OrdinalIgnoreCase)
        }
        function WriteNew([string]$p, [string]$value) {
            Plain $p
            $b = [Text.Encoding]::UTF8.GetBytes($value)
            $f = [IO.File]::Open($p, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
            try { $f.Write($b, 0, $b.Length); $f.Flush($true) } finally { $f.Dispose() }
        }
        function InTransaction([string]$tx, [string]$child, [string]$name) {
            return Under ([IO.Path]::Combine($tx, $child)) $name
        }
        function CheckHash([string]$p, [string]$expect) {
            if ($expect) {
                if ((Hash $p) -ine $expect) { throw "File changed, refusing to replace: $p" }
            } elseif (Exists $p) { throw "Unowned collision: $p" }
        }
        function Rollback([string]$tx, $rows) {
            $complete = $true
            for ($i = $rows.Count - 1; $i -ge 0; $i--) {
                $r = $rows[$i]
                try {
                    $dst = Under $AppDir $r.Name
                    $src = InTransaction $tx 'stage' $r.Name
                    $bak = InTransaction $tx 'backup' $r.Name
                    $discard = InTransaction $tx 'rolled-back' $r.Name
                    if ($r.OldHash) {
                        if (!(Exists $bak)) {
                            # Not applied, or already restored on an earlier recovery attempt.
                            CheckHash $dst $r.OldHash
                            continue
                        }
                        CheckHash $bak $r.OldHash
                        if (Exists $dst) {
                            CheckHash $dst $r.NewHash
                            [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($discard)) | Out-Null
                            if (Exists $discard) { throw "Rollback destination occupied: $discard" }
                            [IO.File]::Replace($bak, $dst, $discard)
                        } else { [IO.File]::Move($bak, $dst) }
                    } else {
                        # A successful move consumes its staged source. Never remove a collision.
                        if (Exists $src) { continue }
                        if (!(Exists $dst)) { continue }
                        CheckHash $dst $r.NewHash
                        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($discard)) | Out-Null
                        if (Exists $discard) { throw "Rollback destination occupied: $discard" }
                        [IO.File]::Move($dst, $discard)
                    }
                } catch { $complete = $false; Log ("Rollback kept files: " + $_.Exception.Message) }
            }
            return $complete
        }
        function Recover([string]$tx) {
            Plain $tx
            if (Exists (Join-Path $tx 'committed')) { throw 'Transaction already committed' }
            if (Exists (Join-Path $tx 'rolledback')) { return }
            $plan = Join-Path $tx 'plan.json'
            Plain $plan
            $decoded = ConvertFrom-Json -InputObject ([IO.File]::ReadAllText($plan, [Text.Encoding]::UTF8))
            $rows = @($decoded)
            $seen = @{}
            foreach ($r in $rows) {
                $name = Relative $r.Name
                if ($seen.ContainsKey($name) -or $r.NewHash -notmatch '^[0-9a-fA-F]{64}$' -or
                    ($r.OldHash -and $r.OldHash -notmatch '^[0-9a-fA-F]{64}$') -or (IsPlugin $name)) {
                    throw 'Invalid recovery plan'
                }
                $seen[$name] = $true
            }
            if (!(Rollback $tx $rows)) { throw "Recovery incomplete. Files retained in $tx" }
            WriteNew (Join-Path $tx 'rolledback') 'ok'
        }
        function StagePackage([string]$root) {
            Add-Type -AssemblyName System.IO.Compression -ErrorAction Stop
            Add-Type -AssemblyName System.IO.Compression.FileSystem -ErrorAction Stop
            Plain $Zip
            $f = [IO.File]::Open($Zip, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::Read)
            try {
                $sha = [Security.Cryptography.SHA256]::Create()
                try { $got = [BitConverter]::ToString($sha.ComputeHash($f)).Replace('-', '') } finally { $sha.Dispose() }
                if ($got -ine $ExpectedSha) { throw 'Package SHA256 mismatch' }
                $f.Position = 0
                $z = New-Object IO.Compression.ZipArchive($f, [IO.Compression.ZipArchiveMode]::Read, $true)
                try {
                    if ($z.Entries.Count -gt 10000) { throw 'Too many archive entries' }
                    $seen = @{}
                    $files = @{}
                    $total = [long]0
                    foreach ($e in $z.Entries) {
                        $isDir = $e.FullName.EndsWith('/')
                        $name = Relative $(if ($isDir) { $e.FullName.Substring(0, $e.FullName.Length - 1) } else { $e.FullName })
                        $kind = ($e.ExternalAttributes -shr 16) -band 0xF000
                        if ($seen.ContainsKey($name) -or ($e.ExternalAttributes -band 0x400) -or
                            ($kind -ne 0 -and $kind -ne 0x8000 -and $kind -ne 0x4000)) { throw "Duplicate/link archive member: $name" }
                        $seen.Add($name, $true)
                        $p = Under $root $name
                        if ($isDir) {
                            if ($e.Length -ne 0) { throw "Invalid directory member: $name" }
                            [IO.Directory]::CreateDirectory($p) | Out-Null
                            continue
                        }
                        if ($e.Length -lt 0 -or $e.Length -gt 536870912) { throw 'Archive member too large' }
                        $total += $e.Length
                        if ($total -gt 1073741824) { throw 'Archive too large' }
                        [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($p)) | Out-Null
                        [IO.Compression.ZipFileExtensions]::ExtractToFile($e, $p, $false)
                        $files.Add($name, $true)
                    }
                    $map = ReadManifest (Under $root $manifestName)
                    if ($files.Count -ne $map.Count + 1) { throw 'Incomplete package manifest' }
                    foreach ($name in $map.Keys) {
                        if (!$files.ContainsKey($name)) { throw "Missing package member: $name" }
                        CheckHash (Under $root $name) $map[$name]
                    }
                    return $map
                } finally { $z.Dispose() }
            } finally { $f.Dispose() }
        }

        $tx = $null
        $rows = @()
        $committed = $false
        $safeRestart = $false
        $locked = $false
        $mutex = $null
        try {
            $AppDir = [IO.Path]::GetFullPath($AppDir).TrimEnd('\','/')
            if ($AppDir -notmatch '^[A-Za-z]:\\.+' -or
                [IO.Path]::GetFullPath($Exe) -ine [IO.Path]::Combine($AppDir, 'InkTeach.exe')) { throw 'Invalid application directory/executable' }
            Plain $AppDir
            Plain $Exe
            $sha = [Security.Cryptography.SHA256]::Create()
            try { $key = [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($AppDir.ToUpperInvariant()))).Replace('-', '') }
            finally { $sha.Dispose() }
            $mutex = New-Object Threading.Mutex($false, ('Global\InkTeach.Update.' + $key))
            try { $locked = $mutex.WaitOne(0) } catch [Threading.AbandonedMutexException] { $locked = $true }
            if (!$locked) { $safeRestart = $false; throw 'Another update is running' }
            $deadline = (Get-Date).AddSeconds(90)
            while ($AppPid -gt 0 -and (Get-Process -Id $AppPid -ErrorAction SilentlyContinue)) {
                if ((Get-Date) -ge $deadline) { $safeRestart = $false; throw 'Application did not exit' }
                Start-Sleep -Milliseconds 300
            }
            $transactions = [IO.Path]::Combine($AppDir, 'assets', '.inkteach-updates')
            Plain $transactions
            if ($RecoverTransaction) {
                $recovery = [IO.Path]::GetFullPath($RecoverTransaction)
                if ([IO.Path]::GetDirectoryName($recovery) -ine $transactions -or [IO.Path]::GetFileName($recovery) -notmatch '^[0-9a-f]{32}$') { throw 'Invalid recovery directory' }
                $safeRestart = $false
                Recover $recovery
                Log "Recovery complete: $recovery"
                exit 0
            }
            if ($ExpectedSha -notmatch '^[0-9a-fA-F]{64}$') { throw 'Missing package SHA256' }
            if ([IO.Directory]::Exists($transactions)) {
                foreach ($d in [IO.Directory]::GetDirectories($transactions)) {
                    Plain $d
                    if ((Exists (Join-Path $d 'plan.json')) -and !(Exists (Join-Path $d 'committed')) -and !(Exists (Join-Path $d 'rolledback'))) {
                        $safeRestart = $false
                        throw "Unfinished transaction; recover first: $d"
                    }
                }
            }
            $oldPath = Under $AppDir $manifestName
            $old = ReadManifest $oldPath
            CheckHash $Exe $old['InkTeach.exe']
            $safeRestart = $true
            [IO.Directory]::CreateDirectory($transactions) | Out-Null
            $tx = Join-Path $transactions ([Guid]::NewGuid().ToString('N'))
            if (Exists $tx) { throw 'Transaction already exists' }
            [IO.Directory]::CreateDirectory($tx) | Out-Null
            $stage = Join-Path $tx 'stage'
            [IO.Directory]::CreateDirectory($stage) | Out-Null
            $new = StagePackage $stage

            # Plugin components have their own updater. Never replace their installed files.
            # Existing root files absent from the new release are also retained.
            $list = New-Object 'System.Collections.Generic.List[object]'
            $names = @($new.Keys | Where-Object { $_ -ine 'InkTeach.exe' -and !(IsPlugin $_) } | Sort-Object)
            $names += $manifestName
            $names += 'InkTeach.exe'
            foreach ($name in $names) {
                $dst = Under $AppDir $name
                $src = InTransaction $tx 'stage' $name
                $oldHash = ''
                if (Exists $dst) {
                    if ($name -ieq $manifestName) { $oldHash = Hash $oldPath }
                    elseif ($old.ContainsKey($name)) { $oldHash = $old[$name] }
                    else { throw "Unowned collision: $dst" }
                    CheckHash $dst $oldHash
                }
                $newHash = Hash $src
                if ($oldHash -and $oldHash -ieq $newHash) { continue }
                $list.Add([pscustomobject]@{ Name=$name; OldHash=$oldHash; NewHash=$newHash })
            }
            $rows = @($list.ToArray())
            WriteNew (Join-Path $tx 'plan.json') (ConvertTo-Json -InputObject $rows -Depth 3 -Compress)
            $count = 0
            foreach ($r in $rows) {
                $dst = Under $AppDir $r.Name
                $src = InTransaction $tx 'stage' $r.Name
                $bak = InTransaction $tx 'backup' $r.Name
                CheckHash $dst $r.OldHash
                CheckHash $src $r.NewHash
                [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dst)) | Out-Null
                Plain $dst
                if ($r.OldHash) {
                    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($bak)) | Out-Null
                    if (Exists $bak) { throw "Backup already exists: $bak" }
                    [IO.File]::Replace($src, $dst, $bak)
                    CheckHash $bak $r.OldHash
                } else { [IO.File]::Move($src, $dst) }
                CheckHash $dst $r.NewHash
                $count++
                if ($NoRestart -and $TestFailAfter -gt 0 -and $count -eq $TestFailAfter) { throw 'Injected test failure' }
            }
            foreach ($r in $rows) { CheckHash (Under $AppDir $r.Name) $r.NewHash }
            WriteNew (Join-Path $tx 'committed') 'ok'
            $committed = $true
            if ($DonePath) {
                try { if (!(Exists $DonePath)) { WriteNew $DonePath (Get-Date -Format 'o') } } catch { Log 'Could not write completion marker' }
            }
            Log "Updated $count files; transaction retained: $tx"
            if (!$NoRestart) { Start-Process -FilePath $Exe }
            exit 0
        } catch {
            Log ("Update failed: " + $_.Exception.Message)
            if (!$committed -and $tx -and (Exists (Join-Path $tx 'plan.json'))) {
                $safeRestart = $false
                try { Recover $tx; $safeRestart = $true; Log 'Rollback complete' } catch { Log $_.Exception.Message }
            }
            if (!$NoRestart) {
                if ($safeRestart -and (Exists $Exe)) {
                    try { Start-Process -FilePath $Exe } catch { Log $_.Exception.Message }
                }
                try {
                    Add-Type -AssemblyName System.Windows.Forms
                    [void][Windows.Forms.MessageBox]::Show("Update could not finish. Files and backups are retained. Log: $log", "InkTeach")
                } catch { # The log still records the error if a GUI dialog is unavailable.
                }
            }
            exit 5
        } finally {
            if ($locked) { $mutex.ReleaseMutex() }
            if ($mutex) { $mutex.Dispose() }
        }
        """;
}
