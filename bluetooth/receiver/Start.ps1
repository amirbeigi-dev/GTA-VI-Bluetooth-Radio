param([ValidateSet('Probe','Live','Compare','SelfTest')][string]$Mode='Probe')
$ErrorActionPreference = 'Stop'
$stage = 'START'
$connection = $null
$engine = $null
$exitCode = 1
$report = [ordered]@{ version='0.5.1-alpha.1'; mode=$Mode; build=[Environment]::OSVersion.Version.Build; result='ERROR' }
. (Join-Path $PSScriptRoot 'WinRT.ps1')
try {
    if (![Environment]::Is64BitProcess) { throw 'Use 64-bit Windows PowerShell.' }
    $stage = 'COMPILE'
    Add-Type -Path (Join-Path $PSScriptRoot 'Receiver.cs') -ReferencedAssemblies 'System.dll','System.Core.dll'
    if ($Mode -eq 'SelfTest') {
        [BTRadio.Receiver]::SelfTest()
        $report.result='SELF_TEST_OK'
        $exitCode=0
    } else {
        $stage = 'DISCOVERY'
        Add-Type -AssemblyName System.Runtime.WindowsRuntime
        $api = [Windows.Media.Audio.AudioPlaybackConnection,Windows.Media.Audio,ContentType=WindowsRuntime]
        $devices = [Windows.Devices.Enumeration.DeviceInformation,Windows.Devices.Enumeration,ContentType=WindowsRuntime]
        $listType = [Windows.Devices.Enumeration.DeviceInformationCollection,Windows.Devices.Enumeration,ContentType=WindowsRuntime]
        $openType = [Windows.Media.Audio.AudioPlaybackConnectionOpenResult,Windows.Media.Audio,ContentType=WindowsRuntime]
        $list = Wait-Async ($devices::FindAllAsync($api::GetDeviceSelector())) $listType
        if (!$list.Count) { throw 'Pair the phone in Windows Bluetooth settings, then run again.' }
        for ($i=0; $i -lt $list.Count; ++$i) { Write-Host ('[{0}] {1}' -f ($i+1),$list[$i].Name) }
        $choice=1
        if ($list.Count -gt 1) { $choice=[int](Read-Host 'Choose phone number') }
        if ($choice -lt 1 -or $choice -gt $list.Count) { throw 'Invalid selection' }
        $phone=$list[$choice-1]
        $stage='CONNECT'
        $connection=$api::TryCreateFromId($phone.Id)
        if (!$connection) { throw 'Could not open A2DP connection' }
        Wait-Async ($connection.StartAsync()) $null
        $opened=Wait-Async ($connection.OpenAsync()) $openType
        $report.open=$opened.Status.ToString()
        if ($report.open -ne 'Success') { throw "A2DP status $($report.open)" }
        Write-Host 'Play music on the phone and select this PC as the Bluetooth speaker.'
        Write-Host 'Use moderate volume. Leave the track running. Q stops the test or live receiver.'
        if ($Mode -eq 'Compare') {
            Write-Host 'Use a continuous song. A = direct (10 s), quiet (4 s), B = buffered (15 s).'
            Write-Host 'Keep the volume low. Output will return to direct playback after B.'
        }
        Read-Host 'Press Enter when you can hear it' | Out-Null
        $stage='CAPTURE'
        $engine=New-Object BTRadio.Receiver
        $report.result=$engine.Run($phone.Id,($Mode -eq 'Live'),($Mode -eq 'Compare'))
        if ($report.result -eq 'COMPARED') {
            Write-Host 'Test finished. Ignore the brief switch back to direct audio.'
            Write-Host '1 = A crackled only, 2 = B crackled only, 3 = both crackled, 4 = both clear, 5 = missing audio or unsure'
            $choice=Read-Host 'Which did you hear? [1-5]'
            $report.listening='unsure'
            if ($choice -match '^[1-5]$') { $report.listening=@('direct_only','buffered_only','both','neither','unsure')[[int]$choice-1] }
            $exitCode=0
        }
        if ($report.result -eq 'PCM_OK') {
            $heard=Read-Host 'Was the laptop quiet for those 4 seconds? [Y/N]'
            $report.quiet=($heard -match '^(y|yes)$')
            if ($report.quiet -and $engine.Restored) { $report.result='PASS'; $exitCode=0 }
            else { $report.result='CHECK_ROUTING' }
        }
    }
} catch {
    $cause=$_.Exception.GetBaseException()
    if ($stage -eq 'COMPILE') { Write-Host $_.Exception.Message }
    $report.errorType=$cause.GetType().Name
    $report.hresult=$cause.HResult.ToString('X8')
    if ($cause -is [OperationCanceledException]) { $report.result='STOPPED'; $exitCode=0 }
    else { Write-Host $cause.Message -ForegroundColor Yellow }
} finally {
    if ($connection) { try { $connection.Dispose() } catch { Write-Warning 'Check Bluetooth connection in Windows.' } }
    if ($engine) {
        $stage=$engine.Stage
        foreach ($k in 'Candidates','Matched','BeforeFrames','BeforePeak','MutedFrames','MutedPeak','VerifiedMute','Restored','Discontinuities','Detail','CaptureCapacity','Direct','Isolated','Stream','PrefillFrames','RenderFrames','RenderStarts','OutputStarves','OutputDrops') { $report[$k]=$engine.$k }
        if ($engine.VerifiedMute -and !$engine.Restored) {
            Write-Warning 'Check the phone A2DP SNK entry in Windows Volume Mixer and unmute it.'
            $report.result='RESTORE_REQUIRED'; $exitCode=1
        }
    }
    $report.stage=$stage
    Write-Host ('Result: '+$report.result+' / '+$stage)
    if ($Mode -ne 'SelfTest') {
        $path=Join-Path (Split-Path $PSScriptRoot -Parent) 'Bluetooth-Diagnostic.json'
        $report | ConvertTo-Json -Depth 4 | Set-Content -Encoding UTF8 -LiteralPath $path
        Write-Host ('Report: '+$path)
    }
}
exit $exitCode
