@echo off
setlocal
set "vswhere=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
for /f "usebackq tokens=*" %%i in (`"%vswhere%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "vs=%%i"
if not defined vs exit /b 1
call "%vs%\Common7\Tools\VsDevCmd.bat" -arch=x64 -host_arch=x64
if errorlevel 1 exit /b 1
cl.exe /nologo /W4 /EHsc /std:c++20 /permissive- "%~dp0reader.cpp" /Fe:"%TEMP%\bt-reader.exe" /Fo:"%TEMP%\bt-reader.obj"
if errorlevel 1 exit /b 1
start "" /wait "build\phone\BluetoothRadio.exe" --test-reader "%TEMP%\bt-reader.exe"
if errorlevel 1 exit /b 1
powershell.exe -NoProfile -MTA -File "%~dp0Bridge.ps1" -Reader "%TEMP%\bt-reader.exe"
exit /b %errorlevel%
