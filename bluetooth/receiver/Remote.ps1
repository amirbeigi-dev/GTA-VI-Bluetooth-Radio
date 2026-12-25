$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'WinRT.ps1')
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$ble=[Windows.Devices.Bluetooth.BluetoothLEDevice,Windows.Devices.Bluetooth,ContentType=WindowsRuntime]
$di=[Windows.Devices.Enumeration.DeviceInformation,Windows.Devices.Enumeration,ContentType=WindowsRuntime]
$col=[Windows.Devices.Enumeration.DeviceInformationCollection,Windows.Devices.Enumeration,ContentType=WindowsRuntime]
$sr=[Windows.Devices.Bluetooth.GenericAttributeProfile.GattDeviceServicesResult,Windows.Devices.Bluetooth,ContentType=WindowsRuntime]
$cr=[Windows.Devices.Bluetooth.GenericAttributeProfile.GattCharacteristicsResult,Windows.Devices.Bluetooth,ContentType=WindowsRuntime]
$status=[Windows.Devices.Bluetooth.GenericAttributeProfile.GattCommunicationStatus,Windows.Devices.Bluetooth,ContentType=WindowsRuntime]
$writerType=[Windows.Storage.Streams.DataWriter,Windows.Storage.Streams,ContentType=WindowsRuntime]
$list=Wait-Async ($di::FindAllAsync($ble::GetDeviceSelectorFromPairingState($true))) $col
if (!$list.Count) { throw 'No paired Bluetooth LE devices. The audio receiver works independently.' }
for ($i=0;$i -lt $list.Count;$i++) { Write-Host ('[{0}] {1}' -f ($i+1),$list[$i].Name) }
$pick=[int](Read-Host 'Select the SAME phone as the audio receiver, or enter 0 to quit')
if ($pick -lt 1 -or $pick -gt $list.Count) { exit 0 }
$device=Wait-Async ($ble::FromIdAsync($list[$pick-1].Id)) $ble
if (!$device) { throw 'Windows did not authorize Bluetooth LE access.' }
$profiles=@(
    @{ name='Apple AMS'; id='89d3502b-0f36-433a-8ef4-c502ad55f8dc'; char='9b3c81d8-57b1-4a8a-b8df-0e56f7ca51c2'; ops=@(0,1,3,4) }
    @{ name='Generic MCS'; id='00001849-0000-1000-8000-00805f9b34fb'; char='00002ba4-0000-1000-8000-00805f9b34fb'; ops=@(1,2,49,48) }
    @{ name='MCS'; id='00001848-0000-1000-8000-00805f9b34fb'; char='00002ba4-0000-1000-8000-00805f9b34fb'; ops=@(1,2,49,48) }
)
$target=$null
$events=@()
$names=@('Play','Pause','Next','Previous')
try {
    foreach ($profile in $profiles) {
        $services=Wait-Async ($device.GetGattServicesForUuidAsync([guid]$profile.id)) $sr
        if ($services.Status.ToString() -ne 'Success' -or !$services.Services.Count) { continue }
        $service=$services.Services[0]
        $chars=Wait-Async ($service.GetCharacteristicsForUuidAsync([guid]$profile.char)) $cr
        if ($chars.Status.ToString() -eq 'Success' -and $chars.Characteristics.Count) {
            $target=$chars.Characteristics[0]; break
        }
        $service.Dispose()
    }
    if (!$target) { throw 'No accessible media control service. Control music on the phone.' }
    foreach ($name in $names) {
        $events+=[Threading.EventWaitHandle]::new($false,[Threading.EventResetMode]::AutoReset,"Local\GTAVI.Bluetooth.$name.1")
    }
    Write-Host ('Remote active via '+$profile.name+'. P play | S pause | N next | B previous | Q quit')
    while ($true) {
        $index=[Threading.WaitHandle]::WaitAny([Threading.WaitHandle[]]$events,100)
        if ([Console]::KeyAvailable) {
            $key=[Console]::ReadKey($true).Key.ToString()
            if ($key -eq 'Q') { break }
            $index=[array]::IndexOf(@('P','S','N','B'),$key)
        }
        if ($index -lt 0 -or $index -gt 3) { continue }
        $writer=$writerType::new()
        try {
            $writer.WriteByte([byte]$profile.ops[$index])
            $sent=Wait-Async ($target.WriteValueAsync($writer.DetachBuffer())) $status
            Write-Host ($names[$index]+' GATT status: '+$sent.ToString())
        } finally { $writer.Dispose() }
    }
} finally {
    foreach ($ev in $events) { $ev.Dispose() }
    if ($target) { $service.Dispose() }
    $device.Dispose()
}
