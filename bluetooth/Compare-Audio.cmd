@echo off
setlocal
title GTA VI Bluetooth Radio - Compare
set "ps=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
if exist "%SystemRoot%\Sysnative\WindowsPowerShell\v1.0\powershell.exe" set "ps=%SystemRoot%\Sysnative\WindowsPowerShell\v1.0\powershell.exe"
"%ps%" -NoProfile -MTA -ExecutionPolicy Bypass -File "%~dp0receiver\Start.ps1" -Mode Compare
set "rc=%errorlevel%"
pause
exit /b %rc%
