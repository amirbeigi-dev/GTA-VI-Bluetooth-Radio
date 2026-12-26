param([Parameter(Mandatory=$true)][string]$Package)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\Manager.ps1" -LibraryOnly
$lab=Join-Path $env:RUNNER_TEMP ("Radio lab "+(New-Id))
$homeDir="$lab\storage"
$cache="$lab\cache"
Ensure-Dir $cache
function Assert-True([bool]$condition,[string]$label) { if (!$condition) { throw $label } }
function Expect-Refusal([scriptblock]$work,[string]$text) {
    try { & $work } catch { if ($_.Exception.Message -match $text) { return }; throw }
    throw "Expected refusal: $text"
}
function Fixture($dir) {
    Ensure-Dir $dir
    Set-Content -LiteralPath "$dir\vodka.exe" -Value 'dummy runner'
    Set-Content -LiteralPath "$dir\other.dat" -Value 'keep'
}
$payload=Get-Package $Package $radioSHA 'Start-Radio.cmd' $cache
$viseDir=Get-Vise $cache
Write-Host 'PASS: pinned VISE and radio downloads, required files present'
$runner="$lab\Test Runner"
Fixture $runner
$original=Digest "$runner\vodka.exe"
$other=Digest "$runner\other.dat"
Assert-True ((Loader-Status $runner) -eq 'missing') 'Clean runner'
Install-Radio $runner $payload $viseDir
Assert-True ((Loader-Status $runner) -eq 'present') 'Missing VISE'
Assert-True (Test-Path -LiteralPath "$runner\$asi") 'Missing plugin'
Toggle-Radio $runner
Assert-True (Test-Path -LiteralPath "$runner\$off") 'Toggle off'
Toggle-Radio $runner
Assert-True (Test-Path -LiteralPath "$runner\$asi") 'Toggle on'
Expect-Refusal { Install-Radio $runner $payload $viseDir } 'Already managed'
Toggle-Radio $runner
Set-Content -LiteralPath "$runner\vise.log" -Value "generated log"
Restore-Radio $runner
Assert-True ((Loader-Status $runner) -eq 'missing') 'Cannot reinstall after restore'
foreach ($rel in @($radioDir,$asi,$off)+$loaderFiles) { Assert-True (!(Test-Path -LiteralPath "$runner\$rel")) $rel }
Check-Hash "$runner\vodka.exe" $original
Check-Hash "$runner\other.dat" $other
Write-Host 'PASS: fresh setup, repeated install refusal, off/on, rollback while disabled'
$runner="$lab\Existing"
Fixture $runner
foreach($rel in $loaderFiles) { Copy-Checked "$viseDir\$rel" "$runner\$rel" }
Ensure-Dir "$runner\$radioDir\music\mine"
Set-Content -LiteralPath "$runner\$radioDir\music\mine\notes.txt" -Value 'stored'
Set-Content -LiteralPath "$runner\$radioDir\radio.ini" -Value 'untouched original'
Set-Content -LiteralPath "$runner\$asi" -Value 'old radio'
Set-Content -LiteralPath "$runner\plugins\other.asi" -Value 'other plugin'
$old=Tree-Hash "$runner\plugins"
$oldCore=Digest "$runner\vise_core.dll"
Install-Radio $runner $payload ''
$s=Read-State $runner
Assert-True ((Tree-Hash "$homeDir\Backups\$($s.id)\$radioDir") -eq (Tree-Hash "$runner\.bt-radio\$($s.id)\old\$radioDir")) 'Backups'
Add-Content -LiteralPath "$runner\$radioDir\radio.ini" -Value 'user changes'
$changed=Digest "$runner\$radioDir\radio.ini"
$copy="$homeDir\Backups\$($s.id)\$asi"
$contents=[IO.File]::ReadAllBytes($copy)
Set-Content -LiteralPath $copy -Value 'bad backup'
Expect-Refusal { Restore-Radio $runner } 'Backup changed'
[IO.File]::WriteAllBytes($copy,$contents)
Restore-Radio $runner
Assert-True ((Tree-Hash "$runner\plugins") -eq $old) 'Original radio or other plugin changed'
Check-Hash "$runner\.bt-radio\$($s.id)\after\$radioDir\radio.ini" $changed
Check-Hash "$runner\vise_core.dll" $oldCore
Write-Host 'PASS: existing radio, other plugins, changed settings, corrupt backup refusal and verified restore'
$runner="$lab\Conflict"
Fixture $runner
Set-Content -LiteralPath "$runner\xinput1_4.dll" -Value 'different loader'
$old=Tree-Hash $runner
Expect-Refusal { Install-Radio $runner $payload $viseDir } 'ambiguous'
Assert-True ((Tree-Hash $runner) -eq $old) 'Conflict changed files'
Save-Folder $runner
$copy=(Get-ChildItem -LiteralPath "$homeDir\SaveCopies" -Directory)[0].FullName
Assert-True ((Tree-Hash $copy) -eq $old) 'Save snapshot mismatch'
Write-Host 'PASS: loader conflict and manual snapshot'
$runner="$lab\Interrupted"
Fixture $runner
# A file where a directory is needed makes placement fail after the VISE files have moved.
Set-Content -LiteralPath "$runner\plugins" -Value 'obstruction'
$guard=Digest "$runner\plugins"
$refused=$false
try { Install-Radio $runner $payload $viseDir } catch { $refused=$true }
Assert-True $refused 'Expected a failed install'
Check-Hash "$runner\plugins" $guard
foreach ($rel in $loaderFiles+@('.bt-radio\active.json')) { Assert-True (!(Test-Path -LiteralPath "$runner\$rel")) $rel }
Write-Host 'PASS: install failure leaves original files in place'
# Inject an error precisely at the last rename, after staging the five loader files and radio folder.
& {
    $runner="$lab\Late failure"
    Fixture $runner
    $originalMove=${function:Move-Unique}
    $marker="$lab\late-failure-observed"
    function Move-Unique($from,$to) {
        if ($to -eq "$runner\$asi" -and $from.Contains('\stage\')) {
            foreach($rel in $loaderFiles+@($radioDir)) {
                Assert-True (Test-Path -LiteralPath "$runner\$rel") "Not staged yet: $rel"
            }
            Set-Content -LiteralPath $marker -Value 'late failure'
            throw 'Test failure during final placement'
        }
        & $originalMove $from $to
    }
    Expect-Refusal { Install-Radio $runner $payload $viseDir } 'Test failure during final placement'
    Assert-True (Test-Path -LiteralPath $marker) 'Did not reach failure injection'
    foreach ($rel in $loaderFiles+@($radioDir,$asi,'.bt-radio\active.json')) {
        Assert-True (!(Test-Path -LiteralPath "$runner\$rel")) "Failed to roll back: $rel"
    }
    Write-Host 'PASS: forced failure after VISE and radio directory placement restored the clean runner'
}
