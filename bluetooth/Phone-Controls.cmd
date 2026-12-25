@echo off
setlocal
title GTA VI Bluetooth Radio - Remote
set "ps=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
if exist "%SystemRoot%\Sysnative\WindowsPowerShell\v1.0\powershell.exe" set "ps=%SystemRoot%\Sysnative\WindowsPowerShell\v1.0\powershell.exe"
"%ps%" -NoProfile -MTA -ExecutionPolicy Bypass -File "%~dp0receiver\Remote.ps1"
set "rc=%errorlevel%"
pause
exit /b %rc%
