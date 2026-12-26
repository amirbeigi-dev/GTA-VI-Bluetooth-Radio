param([string]$Dir='build/fixture',[string]$Output='build/TestSetup.exe',[switch]$Fixture)
$ErrorActionPreference='Stop'
$root=${env:ProgramFiles(x86)}
$vs=& "$root\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products '*' -requires Microsoft.Component.MSBuild -property installationPath
$csc="$vs\MSBuild\Current\Bin\Roslyn\csc.exe"
if($Fixture){
    New-Item "$Dir/plugins/gta6-custom-radio/stations/Bluetooth" -ItemType Directory -Force | Out-Null
    Set-Content "$Dir/plugins/Bluetooth-Radio.asi" 'fixture'
    Set-Content "$Dir/plugins/gta6-custom-radio/BluetoothRadio.exe" 'fixture'
    Set-Content "$Dir/plugins/gta6-custom-radio/radio.ini" 'fixture'
}
Add-Type -AssemblyName System.Drawing
$image=[Drawing.Bitmap]::new(512,512)
$g=[Drawing.Graphics]::FromImage($image)
$g.SmoothingMode='AntiAlias'
$g.TextRenderingHint='AntiAliasGridFit'
$rect=[Drawing.Rectangle]::new(0,0,512,512)
$gradient=[Drawing.Drawing2D.LinearGradientBrush]::new($rect,[Drawing.Color]::FromArgb(15,18,70),[Drawing.Color]::FromArgb(20,125,231),48)
$g.FillRectangle($gradient,$rect)
$pen=[Drawing.Pen]::new([Drawing.Color]::FromArgb(68,246,248),16)
$pen.StartCap='Round'
$pen.EndCap='Round'
$h=@(34,88,148,68,106,210,112,168,80,124,46)
for($i=0;$i -lt $h.Length;$i++){
    $x=76+36*$i
    $g.DrawLine($pen,$x,177-$h[$i]/2,$x,177+$h[$i]/2)
}
$font=[Drawing.Font]::new('Arial',51,[Drawing.FontStyle]::Bold,[Drawing.GraphicsUnit]::Pixel)
$format=[Drawing.StringFormat]::new()
$format.Alignment='Center'
$g.DrawString('BLUETOOTH',$font,[Drawing.Brushes]::White,[Drawing.PointF]::new(256,313),$format)
$g.DrawString('R A D I O',$font,[Drawing.Brushes]::Cyan,[Drawing.PointF]::new(256,377),$format)
$image.Save((Join-Path (Resolve-Path $Dir).Path 'plugins/gta6-custom-radio/stations/Bluetooth/logo.png'),[Drawing.Imaging.ImageFormat]::Png)
$g.Dispose()
$image.Dispose()
$archive=Join-Path $env:RUNNER_TEMP "radio-$([guid]::NewGuid()).zip"
Compress-Archive -Path "$Dir/plugins" -DestinationPath $archive
& $csc /nologo /target:winexe /platform:x64 /optimize+ "/out:$Output" "/resource:$archive,Payload.zip" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "$PSScriptRoot/Setup.cs"
if($LASTEXITCODE){throw 'Installer compilation failed'}
$p=Start-Process -FilePath $Output -ArgumentList '--test' -Wait -PassThru
if($p.ExitCode){Get-Content setup-error.log;throw 'Failed upgrade and recovery test'}
Write-Output 'PASS upgrade, VISE detection, injected fault, disabled plugin rollback, preserved prior receipt and settings'
