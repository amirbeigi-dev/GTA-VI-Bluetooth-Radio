# SPDX-License-Identifier: GPL-3.0-or-later
# Windows PowerShell 5.1. No admin rights, no background service.
param([switch]$LibraryOnly)
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2
$homeDir=Join-Path $env:LOCALAPPDATA 'GTAVIBluetoothRadio'
$radioZip=Join-Path $PSScriptRoot 'GTA-VI-Bluetooth-Radio-0.1.0-alpha.2.zip'
$radioSHA='296490bf2c35e3dcb79b6235854681837a88c249e2bfc3f0c8a7dc6c8ad4cbee'
$viseURL='https://github.com/letilav0/VISE/releases/download/v0.9.10/VISE-Runner-Bundle-0.9.10-windows-x64.zip'
$viseSHA='41347f3544e188437c1a8f82ca8f8cfaa033301bb4f0f22086ae75ad530d2468'
$loaderFiles=@('profiles\1.0.2.1.json','profiles\natives.1.0.2.1.json','vise.ini','vise_core.dll','xinput1_4.dll')
$radioDir='plugins\gta6-custom-radio'
$asi=$radioDir+'.asi'
$off=$asi+'.off'
$altOff='plugins\disabled\gta6-custom-radio.asi'
function New-Id { return [guid]::NewGuid().ToString('N') }
function Ensure-Dir($path) { [void][IO.Directory]::CreateDirectory($path) }
function Check-Path($path) {
    $p=[IO.Path]::GetFullPath($path)
    if ($p -notmatch '^[A-Za-z]:\\') { throw 'Choose a local drive.' }
    while ($p) {
        if (Test-Path -LiteralPath $p) {
            if (([IO.File]::GetAttributes($p) -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
                throw "Linked paths are not supported: $p"
            }
        }
        $p=[IO.Path]::GetDirectoryName($p)
    }
}
function Check-Closed {
    if (Get-Process -Name 'vodka','vodka-launcher','game_scarlett_master' -ErrorAction SilentlyContinue) {
        throw 'Exit the game and close VODKA Launcher completely, including its tray icon.'
    }
}
function Digest($path) { return (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash }
function Check-Hash($path,$expected) {
    if (!(Test-Path -LiteralPath $path -PathType Leaf) -or (Digest $path) -ne $expected) { throw "Hash check failed: $path" }
}
function Tree-Hash($p) {
    # Include names, file types, empty directories and contents. Reject links before recursion.
    $item=Get-Item -LiteralPath $p -Force
    if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Link in selected tree: $p" }
    if (!$item.PSIsContainer) { return ('F'+(Digest $p)) }
    $lines=@(foreach ($child in (Get-ChildItem -LiteralPath $p -Force | Sort-Object Name)) {
        $child.Name+'|'+(Tree-Hash $child.FullName)
    })
    $hash=[Security.Cryptography.SHA256]::Create()
    try { return ('D'+[BitConverter]::ToString($hash.ComputeHash([Text.Encoding]::UTF8.GetBytes(($lines -join "`n"))))) }
    finally { $hash.Dispose() }
}
function Copy-Checked($from,$to) {
    Check-Path $from
    Check-Path $to
    if (Test-Path -LiteralPath $to) { throw "Destination exists: $to" }
    if (($to+'\').StartsWith(($from.TrimEnd('\')+'\'),[StringComparison]::OrdinalIgnoreCase)) { throw 'Nested backup refused.' }
    $hash=Tree-Hash $from
    Ensure-Dir ([IO.Path]::GetDirectoryName($to))
    Copy-Item -LiteralPath $from -Destination $to -Recurse -Force
    if ((Tree-Hash $to) -ne $hash -or (Tree-Hash $from) -ne $hash) { throw "Backup verification failed: $from" }
}
function Move-Unique($from,$to) {
    Check-Path $from
    Check-Path $to
    Ensure-Dir ([IO.Path]::GetDirectoryName($to))
    if ([IO.Directory]::Exists($from)) { [IO.Directory]::Move($from,$to) }
    else { [IO.File]::Move($from,$to) }
}
function Check-Root($root) {
    Check-Path $root
    if (!(Test-Path -LiteralPath "$root\vodka.exe" -PathType Leaf)) { throw 'Select the folder with vodka.exe.' }
    foreach ($rel in @($asi,$off,$altOff,$radioDir,'.bt-radio\active.json','xinput1_4.dll.off','plugins\.disabled\gta6-custom-radio.asi')+$loaderFiles) {
        Check-Path (Join-Path $root $rel)
    }
}
function Loader-Status($root) {
    if (Test-Path -LiteralPath "$root\xinput1_4.dll.off") { return 'disabled-or-conflict' }
    $found=@($loaderFiles | Where-Object { Test-Path -LiteralPath "$root\$_" -PathType Leaf })
    if ($found.Count -ge 4 -and $found -contains 'xinput1_4.dll' -and $found -contains 'vise_core.dll' -and
        $found -contains $loaderFiles[0] -and $found -contains $loaderFiles[1]) { return 'present' }
    foreach ($rel in $loaderFiles+@('ViceHook.dll','xinput1_4_orig.dll','vise-bundle.json','vise.log','mods\ViceHook.dll')) {
        if (Test-Path -LiteralPath "$root\$rel") { return 'partial-or-conflict' }
    }
    if (@(Get-ChildItem -LiteralPath "$root\plugins" -Filter '*.asi' -Force -ErrorAction SilentlyContinue).Count) { return 'unidentified-plugins' }
    return 'missing'
}
function Get-Package($archive,$sha,$entry,$base) {
    Check-Hash $archive $sha
    $out=Join-Path $base (New-Id)
    Expand-Archive -LiteralPath $archive -DestinationPath $out
    $matchesFound=@(Get-ChildItem -LiteralPath $out -Filter $entry -Recurse -File)
    if ($matchesFound.Count -ne 1) { throw "Unexpected archive layout for $entry" }
    return $matchesFound[0].DirectoryName
}
function Get-Vise($cache) {
    Check-Path $cache
    Ensure-Dir $cache
    $file=Join-Path $cache 'VISE-0.9.10.zip'
    if (!(Test-Path -LiteralPath $file)) {
        $tmp=Join-Path $cache ((New-Id)+'.zip')
        Write-Host 'Downloading VISE 0.9.10 from GitHub and checking its SHA-256...'
        $ProgressPreference='SilentlyContinue'
        Invoke-WebRequest -UseBasicParsing -Uri $viseURL -OutFile $tmp -TimeoutSec 120
        Check-Hash $tmp $viseSHA
        Move-Unique $tmp $file
    }
    $dir=Get-Package $file $viseSHA 'vise_core.dll' $cache
    foreach ($rel in $loaderFiles) {
        if (!(Test-Path -LiteralPath "$dir\$rel" -PathType Leaf)) { throw "Missing VISE file: $rel" }
    }
    return $dir
}
function Read-State($root) {
    $s=Get-Content -LiteralPath "$root\.bt-radio\active.json" -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($s.id -notmatch '^[a-f0-9]{32}$' -or $s.root -ne $root -or $s.addedVise -isnot [bool]) { throw 'Wrong or invalid install receipt.' }
    return $s
}
function Get-Plugin($root) {
    $items=@(@($asi,$off,$altOff,'plugins\.disabled\gta6-custom-radio.asi') | Where-Object { Test-Path -LiteralPath "$root\$_" })
    if ($items.Count -gt 1) { throw 'Multiple Custom Radio plugins found. No changes made.' }
    if ($items.Count) { return $items[0] }
    return ''
}
function Toggle-Radio($root) {
    Check-Closed
    Check-Root $root
    $s=Read-State $root
    $rel=Get-Plugin $root
    if (!$rel) { throw 'Managed plugin not found.' }
    Check-Hash "$root\$rel" $s.pluginHash
    if ($rel -eq $asi) { Move-Unique "$root\$asi" "$root\$off"; Write-Host 'Radio OFF for the next launch.' }
    else { Move-Unique "$root\$rel" "$root\$asi"; Write-Host 'Radio ON for the next launch.' }
}
function Save-Folder($source) {
    Check-Closed
    $dest=Join-Path $homeDir ('SaveCopies\'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'-'+(New-Id))
    Copy-Checked $source $dest
    Write-Host "Verified save copy: $dest" -ForegroundColor Green
}
function Restore-Radio($root) {
    Check-Closed
    Check-Root $root
    $s=Read-State $root
    $work="$root\.bt-radio\$($s.id)"
    $backup="$homeDir\Backups\$($s.id)"
    Check-Path $work
    Check-Path $backup
    $plug=Get-Plugin $root
    $plan=@($asi,$radioDir)
    $keepLoader=$false
    if ($s.addedVise) {
        $others=@(Get-ChildItem -LiteralPath "$root\plugins" -File -Filter '*.asi' -Force -ErrorAction SilentlyContinue | Where-Object Name -ne 'gta6-custom-radio.asi')
        if ($others.Count -or (Test-Path -LiteralPath "$root\xinput1_4.dll.off")) {
            $keepLoader=$true
            Write-Warning 'Other plugins or an external loader toggle detected. Keeping shared VISE.'
        } else { $plan+=@('xinput1_4.dll','vise_core.dll','vise.ini',$loaderFiles[1],$loaderFiles[0]) }
    }
    # Validate all originals and executable identities before changing anything.
    foreach ($rel in $plan) {
        $original=$s.before.PSObject.Properties[$rel]
        $target=if ($rel -eq $asi -and $plug) { $plug } else { $rel }
        $path="$root\$target"
        foreach ($f in @($path,"$work\old\$rel","$work\after\$rel","$work\stage\$rel","$backup\$rel")) { Check-Path $f }
        if ($null -ne $original) {
            if ((Tree-Hash "$backup\$rel") -ne $original.Value) { throw "Backup changed: $rel" }
            if (Test-Path -LiteralPath "$work\old\$rel") {
                if ((Tree-Hash "$work\old\$rel") -ne $original.Value) { throw "Original changed: $rel" }
            } elseif (!(Test-Path -LiteralPath "$root\$rel") -or (Tree-Hash "$root\$rel") -ne $original.Value) {
                throw "Missing original: $rel. Verified backup in $backup"
            } else { continue }
        }
        if (Test-Path -LiteralPath "$work\stage\$rel") { continue }
        if (Test-Path -LiteralPath $path) {
            if ($rel -match '\.(dll|asi)$' -and (Tree-Hash $path) -ne $s.installed.PSObject.Properties[$rel].Value) {
                throw "A different executable is now present: $rel. Preserved all files."
            }
            if (Test-Path -LiteralPath "$work\after\$rel") { throw "Restore collision: $rel" }
            [void](Tree-Hash $path)
        }
    }
    foreach ($rel in $plan) {
        $hasOriginal=$null -ne $s.before.PSObject.Properties[$rel]
        $saved="$work\old\$rel"
        if ($hasOriginal -and !(Test-Path -LiteralPath $saved)) { continue }
        $target=if ($rel -eq $asi -and $plug) { $plug } else { $rel }
        if (!(Test-Path -LiteralPath "$work\stage\$rel") -and (Test-Path -LiteralPath "$root\$target")) {
            Move-Unique "$root\$target" "$work\after\$rel"
        }
        if ($hasOriginal) {
            Move-Unique $saved "$root\$rel"
            if ((Tree-Hash "$root\$rel") -ne $s.before.PSObject.Properties[$rel].Value) { throw 'Restore check failed.' }
        }
    }
    if ($s.addedVise -and !$keepLoader -and (Test-Path -LiteralPath "$root\vise.log" -PathType Leaf)) {
        # A clean install refuses a pre-existing log. Keep new logs with the retired files.
        Move-Unique "$root\vise.log" "$work\after\vise.log"
    }
    Move-Unique "$root\.bt-radio\active.json" "$work\restored.json"
    Write-Host "Radio restored. New settings retained in $work\after" -ForegroundColor Green
    if ($s.addedVise -and !$keepLoader) { Write-Host 'Removed the loader files added by this setup. Runtime logs may remain.' }
}
function Install-Radio($root,$payload,$vise) {
    Check-Closed
    Check-Root $root
    if (Test-Path -LiteralPath "$root\.bt-radio\active.json") { throw 'Already managed. Use Toggle or Restore.' }
    $status=Loader-Status $root
    $add=![string]::IsNullOrEmpty($vise)
    if (($add -and $status -ne 'missing') -or (!$add -and $status -ne 'present')) { throw "Loader changed or ambiguous: $status" }
    $plug=Get-Plugin $root
    if ($plug -and $plug -ne $asi) { throw 'Disabled Custom Radio found. No changes made.' }
    if (Test-Path -LiteralPath "$root\mods\gta6-custom-radio.asi") { throw 'Duplicate in Native mods. No changes made.' }
    $id=New-Id
    $work="$root\.bt-radio\$id"
    $backup="$homeDir\Backups\$id"
    Check-Path $work
    Check-Path $backup
    if ($homeDir.StartsWith(($root.TrimEnd('\')+'\'),[StringComparison]::OrdinalIgnoreCase)) { throw 'Choose a runner outside the backup location.' }
    $plan=@($radioDir,$asi)
    if ($add) { $plan=$loaderFiles+$plan }
    $s=[ordered]@{id=$id; root=$root; addedVise=$add; before=@{}; installed=@{}; pluginHash=(Digest "$payload\$asi")}
    # Prepare and verify every file before moving any existing item.
    foreach ($rel in $plan) {
        $src=if ($loaderFiles -contains $rel) { "$vise\$rel" } else { "$payload\$rel" }
        Copy-Checked $src "$work\stage\$rel"
        $s.installed[$rel]=Tree-Hash "$work\stage\$rel"
        if (Test-Path -LiteralPath "$root\$rel") {
            if ($loaderFiles -contains $rel) { throw 'Refusing to replace an existing loader file.' }
            Copy-Checked "$root\$rel" "$backup\$rel"
            $s.before[$rel]=Tree-Hash "$backup\$rel"
        }
    }
    Ensure-Dir $backup
    $s | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath "$backup\receipt.json" -Encoding UTF8
    Copy-Checked "$backup\receipt.json" "$work\pending.json"
    Check-Closed
    Move-Unique "$work\pending.json" "$root\.bt-radio\active.json"
    try {
        foreach ($rel in @($asi,$radioDir)) {
            if ($s.before.ContainsKey($rel)) {
                if ((Tree-Hash "$root\$rel") -ne $s.before[$rel]) { throw 'Original changed during backup.' }
                Move-Unique "$root\$rel" "$work\old\$rel"
            }
        }
        foreach ($rel in $plan) {
            Move-Unique "$work\stage\$rel" "$root\$rel"
            if ((Tree-Hash "$root\$rel") -ne $s.installed[$rel]) { throw "Install check failed: $rel" }
        }
    } catch {
        $reason=$_.Exception.Message
        Write-Warning 'Install interrupted. Restoring originals.'
        Restore-Radio $root
        throw $reason
    }
    Write-Host "Installed and verified. Receipt and original copies: $backup" -ForegroundColor Green
}
function Pick-Runner {
    $picker=New-Object System.Windows.Forms.OpenFileDialog
    $picker.Title='Select vodka.exe in your VODKA installation'
    $picker.Filter='VODKA runner (vodka.exe)|vodka.exe'
    if ($picker.ShowDialog() -ne 'OK') { return }
    if ([IO.Path]::GetFileName($picker.FileName) -ne 'vodka.exe') { throw 'Select vodka.exe.' }
    return [IO.Path]::GetDirectoryName($picker.FileName)
}
function Open-RadioManager {
    Add-Type -AssemblyName System.Windows.Forms
    $root=Pick-Runner
    if (!$root) { return }
    Check-Root $root
    $cache="$homeDir\Packages"
    Check-Path $cache
    while ($true) {
        $loader=Loader-Status $root
        $plugin=Get-Plugin $root
        $managed=Test-Path -LiteralPath "$root\.bt-radio\active.json"
        Write-Host "`nVODKA: $root`nVISE files: $loader | Managed: $managed | Radio: $plugin" -ForegroundColor Cyan
        Write-Host '1  Back up a game save folder (optional, choose its actual location)'
        Write-Host '2  Install Bluetooth Radio with verified backup'
        Write-Host '3  Turn Bluetooth Radio off / on for next launch'
        Write-Host '4  Restore files from before installation'
        Write-Host '5  Open backup location'
        Write-Host '0  Exit'
        $action=Read-Host 'Choose'
        switch ($action) {
            '1' {
                Check-Closed
                $folder=New-Object System.Windows.Forms.FolderBrowserDialog
                $folder.Description='Choose only your game save folder. This creates a verified copy.'
                $folder.ShowNewFolderButton=$false
                if ($folder.ShowDialog() -eq 'OK') { Save-Folder $folder.SelectedPath }
            }
            '2' {
                Check-Closed
                if ($managed) { throw 'Already managed. Use Toggle or Restore.' }
                if ($loader -notin @('missing','present')) { throw "VISE: $loader. No files replaced. Check the launcher and previous mods." }
                Write-Host 'Existing Custom Radio files will be backed up and set aside. Game data and saves are not modified.'
                if ($loader -eq 'missing') {
                    Write-Host 'VISE is missing. Setup will download the official VISE 0.9.10 bundle and verify SHA-256.'
                    Write-Host 'Adds xinput1_4.dll, vise_core.dll, vise.ini and two profiles. No menu or keyboard plugins.'
                } else { Write-Host 'Keeping the existing VISE files. Presence does not verify compatibility.' }
                if ((Read-Host 'Type INSTALL to proceed') -ne 'INSTALL') { continue }
                Ensure-Dir $cache
                $payload=Get-Package $radioZip $radioSHA 'Start-Radio.cmd' $cache
                $vise=''
                if ($loader -eq 'missing') { $vise=Get-Vise $cache }
                Install-Radio $root $payload $vise
                Write-Host 'Run Start-Radio.cmd from your extracted manager folder. Wait for Live, then launch VODKA.'
            }
            '3' { Toggle-Radio $root }
            '4' { if ((Read-Host 'Close the game. Type RESTORE to restore previous files') -eq 'RESTORE') { Restore-Radio $root } }
            '5' { if (Test-Path -LiteralPath $homeDir) { Invoke-Item -LiteralPath $homeDir } else { Write-Host 'No backups yet.' } }
            '0' { return }
        }
    }
}
if (!$LibraryOnly) {
    try { Open-RadioManager }
    catch { Write-Host $_.Exception.Message -ForegroundColor Yellow; exit 1 }
}
