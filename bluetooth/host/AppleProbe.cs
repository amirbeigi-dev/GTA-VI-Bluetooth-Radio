// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;

namespace BTRadio {
sealed partial class Media {
    // The Windows connection operation can outlive the app's wait. Keep the
    // result private until adopted and release late results without publishing.
    sealed class AppleProbe : IDisposable {
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly CancellationTokenSource stop;
        readonly Task work;
        readonly Media player=new Media();
        BluetoothLEDevice device;
        GattDeviceServicesResult services;
        GattCharacteristic command;
        volatile string phase="open";
        bool ended;
        internal bool Ready {get;private set;}
        internal bool Finished=>Ready || ended;
        internal AppleProbe(string peer,int rev,CancellationToken token){
            stop=CancellationTokenSource.CreateLinkedTokenSource(token);
            work=Open(peer,rev,stop.Token);
        }
        async Task Open(string peer,int rev,CancellationToken token){
            try{
                device=await OpenOnTray(peer,null,rev,token);
                token.ThrowIfCancellationRequested();
                if(rev!=bindingRevision || device==null){phase="access denied";return;}
                phase=device.ConnectionStatus==BluetoothConnectionStatus.Connected?"query connected":"query offline";
                services=await device.GetGattServicesForUuidAsync(ams,BluetoothCacheMode.Uncached);
                token.ThrowIfCancellationRequested();
                if(rev!=bindingRevision)return;
                if(services.Status!=GattCommunicationStatus.Success){phase=services.Status.ToString();return;}
                var service=services.Services.FirstOrDefault(s=>s.Uuid==ams);
                if(service==null){phase="no Apple service";return;}
                phase="subscribe";
                command=await player.PrepareService(service,device,token,rev,true);
                token.ThrowIfCancellationRequested();
                phase=command==null?"unavailable":"AMS ready";
            }catch(OperationCanceledException){phase="cancelled";}
             catch(Exception ex){phase+=" failed 0x"+ex.HResult.ToString("X8");}
        }
        // Called only by the session owner. No background writer to tray state.
        internal bool Poll(){
            if(Finished)return Ready;
            var elapsed=clock.ElapsedMilliseconds;
            bool complete=work.IsCompleted;
            if(!complete && elapsed<20000){
                discovery=phase+" "+(elapsed/1000)+"s";
                return false;
            }
            discovery=(complete?phase:"timeout "+phase)+" "+(elapsed/1000)+"s";
            Host.Log("Remote AMS "+discovery);
            Ready=complete && command!=null && !stop.IsCancellationRequested;
            if(!Ready)Dispose();
            return Ready;
        }
        internal Task Run(int rev,HandsetRemote keys){
            return player.Drive(command,true,device,stop.Token,rev,keys);
        }
        public void Dispose(){
            if(ended)return;
            ended=true;
            stop.Cancel();
            work.ContinueWith(_=>{
                try{
                    if(services!=null && services.Services!=null)
                        foreach(var svc in services.Services)svc.Dispose();
                }catch(Exception){Host.Log("Service cleanup failed");}
                finally{device?.Dispose();stop.Dispose();}
            },TaskScheduler.Default);
        }
    }

    enum PathChoice { Wait, Keys, Apple, End }
    static PathChoice ChoosePath(bool valid,bool ready,bool keys,bool finished,bool expire){
        if(!valid)return PathChoice.End;
        if(ready)return PathChoice.Apple;
        if(keys)return PathChoice.Keys;
        return finished && expire?PathChoice.End:PathChoice.Wait;
    }
    static void TestProbe(){
        if(ChoosePath(true,false,true,false,false)!=PathChoice.Keys ||
           ChoosePath(true,false,true,true,true)!=PathChoice.Keys ||
           ChoosePath(true,true,true,true,false)!=PathChoice.Apple ||
           ChoosePath(false,true,true,true,false)!=PathChoice.End ||
           ChoosePath(true,false,false,true,true)!=PathChoice.End ||
           ChoosePath(true,false,false,false,false)!=PathChoice.Wait)
            throw new Exception("Parallel phone controls");
    }
}
}
