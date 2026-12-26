param([string]$Out='build/phone')
$ErrorActionPreference='Stop'
New-Item -ItemType Directory -Force $Out | Out-Null
$root=${env:ProgramFiles(x86)}
$vs=& "$root\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products '*' -requires Microsoft.Component.MSBuild -property installationPath
$csc="$vs\MSBuild\Current\Bin\Roslyn\csc.exe"
$winmd=(Get-ChildItem "$root\Windows Kits\10\UnionMetadata\10.*\Windows.winmd" | Sort-Object FullName -Descending | Select-Object -First 1).FullName
$ref="$root\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8"
$rt=(Get-ChildItem "$env:windir\Microsoft.NET\Framework64\v4.0.30319\System.Runtime.WindowsRuntime.dll","$ref\System.Runtime.WindowsRuntime.dll","$root\Reference Assemblies\Microsoft\Framework\.NETCore\v4.5\System.Runtime.WindowsRuntime.dll" -ErrorAction SilentlyContinue | Select-Object -First 1).FullName
if(!$rt){$rt=(Get-ChildItem "$env:windir\Microsoft.NET\assembly\GAC_MSIL\System.Runtime.WindowsRuntime\*\System.Runtime.WindowsRuntime.dll" | Select-Object -First 1).FullName}
if(!$rt -or !$winmd){ throw 'WinRT SDK missing' }
$facades=@('System.Runtime','System.Threading.Tasks','System.Collections','System.IO','System.Runtime.InteropServices.WindowsRuntime') | ForEach-Object { if(Test-Path "$ref\Facades\$_.dll"){"/r:$ref\Facades\$_.dll"} }
& $csc /nologo /target:winexe /platform:x64 /optimize+ "/out:$Out/BluetoothRadio.exe" "/r:$winmd" "/r:$rt" @facades /r:System.Windows.Forms.dll /r:System.Drawing.dll "$PSScriptRoot/../receiver/Receiver.cs" "$PSScriptRoot/*.cs"
if($LASTEXITCODE){throw 'Receiver build failed'}
$p=Start-Process -FilePath "$Out/BluetoothRadio.exe" -ArgumentList '--test' -Wait -PassThru
if($p.ExitCode){throw "Host self-test failed $($p.ExitCode)"}
