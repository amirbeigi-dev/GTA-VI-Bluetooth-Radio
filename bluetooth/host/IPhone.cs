// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;

namespace BTRadio {
sealed partial class Media {
    // FromIdAsync can request Windows consent. Initiate it on the tray STA.
    internal static SynchronizationContext Tray;
    static Task<BluetoothLEDevice> OpenOnTray(string id,BluetoothLEAdvertisementReceivedEventArgs sighting,
                                              int rev,CancellationToken token) {
        var result=new TaskCompletionSource<BluetoothLEDevice>(TaskCreationOptions.RunContinuationsAsynchronously);
        Tray.Post(async _=>{
            try {
                if(token.IsCancellationRequested || rev!=bindingRevision){result.TrySetResult(null);return;}
                var device=sighting==null?await BluetoothLEDevice.FromIdAsync(id):
                    await BluetoothLEDevice.FromBluetoothAddressAsync(sighting.BluetoothAddress,sighting.BluetoothAddressType);
                if(device!=null && (token.IsCancellationRequested || rev!=bindingRevision ||
                    !Matches(id,device.DeviceId,device.DeviceInformation.Pairing.IsPaired))){
                    device.Dispose();device=null;
                }
                result.TrySetResult(device);
            }catch(Exception e){result.TrySetException(e);}
        },null);
        return result.Task;
    }
    static bool Matches(string selected,string actual,bool pairedNow)=>
        pairedNow && !String.IsNullOrWhiteSpace(selected) && String.Equals(selected,actual,StringComparison.OrdinalIgnoreCase);
    // A bounded, user-invoked scan to let Windows resolve the paired identity.
    // No name-only connections and no device addresses persisted or logged.
    static async Task<BluetoothLEAdvertisementReceivedEventArgs> FindPhone(string selected,int rev,CancellationToken ct){
        var watcher=new BluetoothLEAdvertisementWatcher{ScanningMode=BluetoothLEScanningMode.Active};
        var found=new TaskCompletionSource<BluetoothLEAdvertisementReceivedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        var seen=new ConcurrentDictionary<ulong,byte>();
        int finished=0;
        watcher.Received+=async (_,a)=>{
            try{
                if(Volatile.Read(ref finished)!=0 || ct.IsCancellationRequested || rev!=bindingRevision ||
                   !a.IsConnectable || !seen.TryAdd(a.BluetoothAddress,0))return;
                string selector=BluetoothLEDevice.GetDeviceSelectorFromBluetoothAddress(a.BluetoothAddress,a.BluetoothAddressType);
                var list=await DeviceInformation.FindAllAsync(selector);
                if(list.Any(p=>Matches(selected,p.Id,p.Pairing.IsPaired)))found.TrySetResult(a);
            }catch(Exception){ /* unsupported advertisement or stale address */ }
        };
        try{
            watcher.Start();
            for(int i=0;i<40 && rev==bindingRevision;++i) {
                ct.ThrowIfCancellationRequested();
                if(await Task.WhenAny(found.Task,Task.Delay(250,ct))==found.Task)return await found.Task;
                if(watcher.Status==BluetoothLEAdvertisementWatcherStatus.Aborted)break;
            }
        }catch(OperationCanceledException){throw;}
         catch(Exception ex){Host.Log("Scan unavailable "+ex.HResult.ToString("X8"));}
        finally{
            Interlocked.Exchange(ref finished,1);
            if(watcher.Status==BluetoothLEAdvertisementWatcherStatus.Started)watcher.Stop();
        }
        return null;
    }
    static string DiscoveryStatus(bool iphone,bool live,GattCommunicationStatus status){
        if(status==GattCommunicationStatus.Unreachable && iphone)
            return live?"iPhone link failed":"iPhone BLE not seen";
        return "BLE "+status;
    }
    static void TestPhoneSelection(){
        if(!Matches("paired","PAIRED",true) || Matches("paired","another",true) ||
           Matches("paired","paired",false) || Matches("","",true))throw new Exception("BLE identity");
        if(DiscoveryStatus(true,false,GattCommunicationStatus.Unreachable)!="iPhone BLE not seen" ||
           DiscoveryStatus(true,true,GattCommunicationStatus.Unreachable)!="iPhone link failed" ||
           DiscoveryStatus(false,false,GattCommunicationStatus.Unreachable)!="BLE Unreachable")
            throw new Exception("BLE status");
    }
}
}
