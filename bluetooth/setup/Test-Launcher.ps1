# Run with Windows PowerShell on an NTFS test directory.
$ErrorActionPreference='Stop'
$testRoot=Join-Path $env:RUNNER_TEMP ("GTA VI Project & Radio (Test) ! "+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testRoot | Out-Null
Copy-Item -LiteralPath "$PSScriptRoot\Radio-Manager.cmd","$PSScriptRoot\Manager.ps1" -Destination $testRoot
Push-Location -LiteralPath $testRoot
try {
    $file=Join-Path $testRoot 'Manager.ps1'
    $neighbor=Join-Path $testRoot 'Unrelated.ps1'
    Set-Content -LiteralPath $neighbor -Value '# unrelated'
    function Mark-Download($f) {
        Set-Content -LiteralPath $f -Stream Zone.Identifier -Encoding ASCII -Value "[ZoneTransfer]`r`nZoneId=3"
    }
    function Has-Mark($f) {
        return $null -ne (Get-Item -LiteralPath $f -Stream Zone.Identifier -ErrorAction SilentlyContinue)
    }
    function Run-Check($reply,$expected) {
        $output=& cmd.exe /d /v:off /c "echo $reply| Radio-Manager.cmd --check"
        $code=$LASTEXITCODE
        Write-Host ($output -join "`n")
        if ($code -ne $expected) { throw "Unexpected launcher exit $code instead of $expected" }
        if ($expected -eq 0 -and $output -notcontains 'Manager launch check passed.') { throw 'Manager was not loaded.' }
    }
    $before=Get-ExecutionPolicy -List | Out-String
    $hash=(Get-FileHash -LiteralPath $file).Hash
    Mark-Download $file
    Mark-Download $neighbor
    Run-Check N 2
    if (!(Has-Mark $file)) { throw 'Declining changed the file' }
    Run-Check Y 0
    if ((Has-Mark $file) -or !(Has-Mark $neighbor) -or (Get-FileHash -LiteralPath $file).Hash -ne $hash) { throw 'Unexpected file change' }
    Run-Check N 0
    Add-Content -LiteralPath $file -Value '# different file'
    Mark-Download $file
    Run-Check Y 1
    if (!(Has-Mark $file)) { throw 'Changed file was unblocked' }
    if ($before -ne (Get-ExecutionPolicy -List | Out-String)) { throw 'Execution policy changed' }
    Write-Host 'PASS: downloaded manager, decline, verified launch, repeat, mismatch refusal, neighboring files and policy'
} finally { Pop-Location }
# The final child exit code is the expected refusal of a modified file.
# All unexpected outcomes above terminate with a thrown error.
exit 0
