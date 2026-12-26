@echo off
setlocal DisableDelayedExpansion
title Bluetooth Radio - Setup and recovery
set "ps=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
if exist "%SystemRoot%\Sysnative\WindowsPowerShell\v1.0\powershell.exe" set "ps=%SystemRoot%\Sysnative\WindowsPowerShell\v1.0\powershell.exe"
set "BT_MANAGER_FILE=%~dp0Manager.ps1"
set "BT_MANAGER_CHECK=0"
if /i "%~1"=="--check" set "BT_MANAGER_CHECK=1"
set "BT_MANAGER_HASH=ab19acfcdb8ad459038ab9be235c5eb80c4a14fede6f164be977c79b77bdecc1"
"%ps%" -NoProfile -STA -ExecutionPolicy RemoteSigned -Command ^
 "$ErrorActionPreference='Stop'; $p=$env:BT_MANAGER_FILE; try {" ^
 "if (!(Test-Path -LiteralPath $p -PathType Leaf)) { throw 'Extract the full manager ZIP first. Manager.ps1 is missing.' };" ^
 "if ((Get-Item -LiteralPath $p -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Linked scripts are not supported.' };" ^
 "function AssertManager { if ((Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash -ne $env:BT_MANAGER_HASH) { throw 'Manager.ps1 checksum mismatch. Stop and get the complete official manager ZIP.' } }; AssertManager;" ^
 "if ((Get-ExecutionPolicy) -in @('Restricted','AllSigned')) { throw 'This computer requires a different script policy or a signed script. No files changed.' };" ^
 "if (Get-Item -LiteralPath $p -Stream Zone.Identifier -ErrorAction SilentlyContinue) {" ^
 "Write-Host 'Downloaded Manager.ps1 matches the expected SHA-256.'; Write-Host $p;" ^
 "Write-Host 'Only continue if you trust this release. Remove the internet mark from this file only? [Y/N]';" ^
 "if ([Console]::ReadLine() -ne 'Y') { Write-Host 'Cancelled. No files changed.'; exit 2 };" ^
 "AssertManager; Unblock-File -LiteralPath $p; AssertManager; };" ^
 "if ($env:BT_MANAGER_CHECK -eq '1') { & $p -LibraryOnly; Write-Host 'Manager launch check passed.' } else { & $p }; exit 0" ^
 "} catch { Write-Host $_.Exception.Message -ForegroundColor Yellow; exit 1 }"
set "rc=%errorlevel%"
if "%BT_MANAGER_CHECK%"=="0" pause
exit /b %rc%
