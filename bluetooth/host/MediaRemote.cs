// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Storage.Streams;

namespace BTRadio {
sealed partial class Media {
    // HID over GATT, Consumer Control only. One encrypted one-byte input report.
    // No keyboard, pointer, text, volume, pairing requests or global hotkeys.
    sealed class HandsetRemote : IDisposable {
        static readonly byte[] Map={
            0x05,0x0C, 0x09,0x01, 0xA1,0x01, 0x85,0x01, // Consumer Control, report #1
            0x15,0x00, 0x25,0x01, 0x75,0x01, 0x95,0x07,
            0x09,0xB0, 0x09,0xB1, 0x09,0xB5, 0x09,0xB6, // play, pause, next, previous
            0x09,0xB3, 0x09,0xB4, 0x09,0xCD, 0x81,0x02, // fast forward, rewind, toggle
            0x95,0x01, 0x81,0x03, 0xC0
        };
        static readonly byte[] Keys={1,2,4,8,0,16,32,64};
        internal const int Capabilities=1|2|4|8|32|64|128;
        GattServiceProvider provider;
        GattLocalCharacteristic report,control;
        bool started;
        internal string Peer;
        internal bool Ready {
            get {return report!=null && Peer!=null && Recipient()!=null;}
        }
        internal string[] Subscribers(){
            try{
                return report==null?new string[0]:report.SubscribedClients
                    .Where(c=>c.Session.SessionStatus==GattSessionStatus.Active)
                    .Select(c=>c.Session.DeviceId.Id).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            }catch(Exception){return new string[0];}
        }
        internal string Advertising=>provider.AdvertisementStatus.ToString();
        GattSubscribedClient Recipient(){
            try {
                return report.SubscribedClients.FirstOrDefault(c=>
                    c.Session.SessionStatus==GattSessionStatus.Active &&
                    Matches(Peer,c.Session.DeviceId.Id,true));
            } catch(Exception){return null;}
        }

        static IBuffer Buffer(params byte[] bytes){
            using(var writer=new DataWriter()){writer.WriteBytes(bytes);return writer.DetachBuffer();}
        }
        async Task<GattLocalCharacteristic> Field(int uuid,GattCharacteristicProperties properties,params byte[] data){
            var spec=new GattLocalCharacteristicParameters{
                CharacteristicProperties=properties,
                ReadProtectionLevel=GattProtectionLevel.EncryptionRequired,
                WriteProtectionLevel=GattProtectionLevel.EncryptionRequired
            };
            if(data.Length>0)spec.StaticValue=Buffer(data);
            var result=await provider.Service.CreateCharacteristicAsync(Id(uuid),spec);
            if(result.Error!=BluetoothError.Success)throw new IOException("HID field "+uuid.ToString("X")+" "+result.Error);
            return result.Characteristic;
        }
        static async void OnControl(GattLocalCharacteristic sender,GattWriteRequestedEventArgs args){
            var deferral=args.GetDeferral();
            try{
                var request=await args.GetRequestAsync();
                if(request!=null && request.Option==GattWriteOption.WriteWithResponse)request.Respond();
            } catch(Exception){Host.Log("Remote control point closed");}
            finally{deferral.Complete();}
        }
        internal async Task Prepare(bool mediaKeys){
            var adapter=await BluetoothAdapter.GetDefaultAsync();
            if(adapter==null || !adapter.IsPeripheralRoleSupported)throw new NotSupportedException("No BLE peripheral role");
            var result=await GattServiceProvider.CreateAsync(mediaKeys?Id(0x1812):
                new Guid("b225215f-a27a-4835-a9bc-d1dca276fc38"));
            if(result.Error!=BluetoothError.Success)throw new IOException("BLE service "+result.Error);
            provider=result.ServiceProvider;
            if(!mediaKeys)return;
            await Field(0x2A4A,GattCharacteristicProperties.Read,0x11,1,0,2);
            await Field(0x2A4B,GattCharacteristicProperties.Read,Map);
            control=await Field(0x2A4C,GattCharacteristicProperties.WriteWithoutResponse);
            control.WriteRequested+=OnControl;
            report=await Field(0x2A4D,GattCharacteristicProperties.Read|GattCharacteristicProperties.Notify,0);
            report.SubscribedClientsChanged+=OnClients;
            var descriptor=await report.CreateDescriptorAsync(Id(0x2908),new GattLocalDescriptorParameters{
                StaticValue=Buffer(1,1),ReadProtectionLevel=GattProtectionLevel.EncryptionRequired
            });
            if(descriptor.Error!=BluetoothError.Success)throw new IOException("HID report "+descriptor.Error);
        }
        static void OnClients(GattLocalCharacteristic sender,object args){
            Host.Log("Media subscriptions changed");
        }
        internal void Start(){
            provider.StartAdvertising(new GattServiceProviderAdvertisingParameters{IsConnectable=true,IsDiscoverable=true});
            started=true;
        }
        internal bool Failed=>provider.AdvertisementStatus==GattServiceProviderAdvertisementStatus.Aborted;
        public void Dispose(){
            try{if(started)provider.StopAdvertising();}catch(Exception){Host.Log("BLE advertising ended");}
            if(report!=null)report.SubscribedClientsChanged-=OnClients;
            if(control!=null)control.WriteRequested-=OnControl;
            started=false;
        }

        static async Task Press(int index,Func<byte,Task> notify,CancellationToken token){
            if(index<0 || index>=Keys.Length || Keys[index]==0)throw new ArgumentException("Unsupported remote button");
            token.ThrowIfCancellationRequested();
            try{
                await notify(Keys[index]);
                await Task.Delay(index==5 || index==6?350:60,token);
            }finally{
                // A release must go to the original subscriber even if the game closes mid-press.
                await notify(0);
            }
        }
        internal async Task SendKey(int index,CancellationToken token){
            var peer=Recipient();
            if(peer==null)throw new IOException("Remote disconnected");
            await Press(index,async value=>{
                var result=await report.NotifyValueAsync(Buffer(value),peer);
                if(result.Status!=GattCommunicationStatus.Success)throw new IOException("Remote "+result.Status);
            },token);
        }

        internal static async Task Test(){
            if(Id(0x1812).ToString()!="00001812-0000-1000-8000-00805f9b34fb" || Map[1]!=12 || Map[7]!=1)throw new Exception("HID report");
            int[] commands={0,1,2,3,5,6,7};
            int[] usage={0xB0,0xB1,0xB5,0xB6,0xB3,0xB4,0xCD};
            for(int i=0;i<commands.Length;i++){
                var sent=new System.Collections.Generic.List<byte>();
                await Press(commands[i],v=>{sent.Add(v);return Task.CompletedTask;},CancellationToken.None);
                if(!sent.SequenceEqual(new byte[]{(byte)(1<<i),0}) || Map[17+i*2]!=usage[i])throw new Exception("Remote key order");
            }
            using(var cancel=new CancellationTokenSource()){
                int last=-1;
                try{await Press(5,v=>{last=v;cancel.Cancel();return Task.CompletedTask;},cancel.Token);}
                catch(OperationCanceledException){}
                if(last!=0)throw new Exception("Stuck remote key");
            }
            var request=new OneAttempt();
            if(request.Take(0) || request.Take(2) || !request.Take(1) || request.Take(1))
                throw new Exception("One manual discovery per remote");
            if(!RouteKey(true,true,1) || RouteKey(true,true,7) || RouteKey(true,true,0) || RouteKey(true,false,4) || !RouteKey(true,false,7) || RouteKey(false,false,2))
                throw new Exception("Remote route");
        }
    }

    // HID has a discrete Pause key. Never send an automatic toggle or Play.
    static bool RouteKey(bool ready,bool automatic,int ix)=>ready && (automatic?ix==Follow.Pause:ix!=4);
    sealed class OneAttempt {
        bool used;
        internal bool Take(int count){
            if(used || count!=1)return false;
            used=true;
            return true;
        }
    }

    // An incoming subscriber can precede the Windows paired-device snapshot.
    static async Task<DeviceInformation[]> RemoteList(string[] clients,System.Collections.Generic.Dictionary<string,DeviceInformation> resolved,int rev,CancellationToken ct){
        var list=(await DeviceInformation.FindAllAsync(BluetoothLEDevice.GetDeviceSelectorFromPairingState(true),IdentityProperties)).ToList();
        foreach(string id in clients){
            if(list.Any(p=>Matches(id,p.Id,true)))continue;
            DeviceInformation known;
            if(resolved.TryGetValue(id,out known)){
                if(known!=null)list.Add(known);
                continue;
            }
            resolved[id]=null;
            try{
                using(var device=await OpenOnTray(id,null,rev,ct)){
                    if(device!=null)list.Add(resolved[id]=device.DeviceInformation);
                }
            }catch(Exception){Host.Log("Subscriber identity unavailable");}
        }
        return list.ToArray();
    }
    static async Task Invite(DeviceInformation phone,CancellationToken token,int rev,bool keys){
        using(var remoteKeys=new HandsetRemote()){
            State("Preparing remote");
            await remoteKeys.Prepare(keys);
            token.ThrowIfCancellationRequested();
            if(rev!=bindingRevision)return;
            remoteKeys.Start();
            State("Checking paired phones");
            var time=Stopwatch.StartNew();
            var attempt=new OneAttempt();
            var resolved=new System.Collections.Generic.Dictionary<string,DeviceInformation>(StringComparer.OrdinalIgnoreCase);
            while(rev==bindingRevision && time.ElapsedMilliseconds<60000){
                token.ThrowIfCancellationRequested();
                advert=remoteKeys.Advertising;
                var subscribers=remoteKeys.Subscribers();
                var list=await RemoteList(subscribers,resolved,rev,token);
                token.ThrowIfCancellationRequested();
                if(rev!=bindingRevision)return;
                paired=list;
                var saved=Saved(phone);
                var candidates=Candidates(list,phone,saved);
                linkStats="matches="+candidates.Length+" saved="+(saved!="")+" subscribers="+subscribers.Length;
                if(remoteKeys.Peer==null){
                    if(candidates.Length!=1){
                        State(list.Length==0?"No paired BLE":candidates.Length==0?"No matching BLE phone":"Multiple BLE matches");
                        detail=list.Length==0?"Check phone Bluetooth for a new pairing request":"Use Select paired BLE phone";
                    }else if(time.ElapsedMilliseconds>=1000 && attempt.Take(candidates.Length)){
                        remoteKeys.Peer=candidates[0].Id;
                        State("Checking iPhone service");
                        discovery="pending";
                        detail="One request while advertising";
                        try{
                            using(var device=await OpenOnTray(remoteKeys.Peer,null,rev,token)){
                                token.ThrowIfCancellationRequested();
                                if(rev!=bindingRevision)return;
                                if(device==null)discovery="access denied";
                                else{
                                    var result=await device.GetGattServicesForUuidAsync(ams,BluetoothCacheMode.Uncached);
                                    try{
                                        token.ThrowIfCancellationRequested();
                                        if(rev!=bindingRevision)return;
                                        discovery=result.Status.ToString();
                                        var service=result.Status==GattCommunicationStatus.Success?
                                            result.Services.FirstOrDefault(x=>x.Uuid==ams):null;
                                        if(service!=null){
                                            discovery="AMS found";
                                            detail="";
                                            await new Media().Service(service,device,token,rev,true,remoteKeys);
                                            if(rev==bindingRevision)State("Remote ended");
                                            return;
                                        }
                                        if(result.Status==GattCommunicationStatus.Success)discovery="no Apple service";
                                    }finally{if(result.Services!=null)foreach(var svc in result.Services)svc.Dispose();}
                                }
                            }
                        }catch(OperationCanceledException){throw;}
                         catch(Exception ex){discovery="failed 0x"+ex.HResult.ToString("X8");}
                        if(rev!=bindingRevision)return;
                        Host.Log("Remote AMS "+discovery);
                        if(!keys){State("AMS "+discovery);detail="No active Apple service";return;}
                    }
                }
                if(remoteKeys.Peer!=null){
                    if(remoteKeys.Ready && list.Any(p=>Matches(remoteKeys.Peer,p.Id,true))){
                        detail="Media keys available | AMS "+discovery;
                        await new Media().Drive(null,true,null,token,rev,remoteKeys);
                        if(rev==bindingRevision)State("Remote ended");
                        return;
                    }
                    State(subscribers.Length==0?"Waiting for media keys":"Different subscriber");
                    detail="AMS "+discovery+" | "+subscribers.Length+" key subscribers";
                }
                if(remoteKeys.Failed && time.ElapsedMilliseconds>3000){
                    State("Advertising stopped");detail="AMS "+discovery;return;
                }
                await Task.Delay(550,token);
            }
            if(rev==bindingRevision){
                State(remoteKeys.Peer==null?"No BLE match":"No key subscription");
                detail="AMS "+discovery+" | "+linkStats;
                Host.Log(detail);
            }
        }
    }
}
}
