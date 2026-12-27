// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using System.IO.MemoryMappedFiles;
using System.Text;
using System.IO;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Storage.Streams;
using Windows.Media.Control;

namespace BTRadio {
sealed partial class Media {
    static readonly Guid ams=new Guid("89D3502B-0F36-433A-8EF4-C502AD55F8DC"),
        remote=new Guid("9B3C81D8-57B1-4A8A-B8DF-0E56F7CA51C2"),
        update=new Guid("2F7CABCE-808D-411F-9A0C-BB92BA96C102");
    static Guid Id(int n)=>new Guid(n,0,0x1000,0x80,0,0,0x80,0x5f,0x9b,0x34,0xfb);
    static readonly string[] names={"Play","Pause","Next","Previous","Repeat","Forward","Back","Toggle"};
    static readonly byte[] apple={0,1,3,4,7,9,10}, standard={1,2,49,48};
    static volatile Media current=new Media();
    static volatile DeviceInformation[] paired=new DeviceInformation[0];
    static string BindingFile=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GTAVIBluetoothRadio","media-device.txt");
    public static string Label=>current.kind;
    public static bool ReportsPlayback {get { var m=current;lock(m)return m.playing; }}
    volatile string kind="Audio only";
    string title="",artist="";
    int duration,position,mask;
    volatile bool keyReady;
    int Capabilities=>mask|(keyReady?HandsetRemote.Capabilities:0);
    internal static int ParentPid;
    int song;
    bool playing,paused;
    readonly Stopwatch elapsed=new Stopwatch();
    byte[] art;
    static int artId;
    int image;
    static byte[] Bytes(IBuffer buffer) {
        var b=new byte[buffer.Length];
        using(var r=DataReader.FromBuffer(buffer)) r.ReadBytes(b);
        return b;
    }
    static async Task Write(GattCharacteristic c,params byte[] b) {
        using(var w=new DataWriter()) {
            w.WriteBytes(b);
            var mode=c.CharacteristicProperties.HasFlag(GattCharacteristicProperties.Write)?GattWriteOption.WriteWithResponse:GattWriteOption.WriteWithoutResponse;
            var status=await c.WriteValueAsync(w.DetachBuffer(),mode);
            if(status!=GattCommunicationStatus.Success)throw new InvalidOperationException(status.ToString());
        }
    }
    static async Task Listen(GattCharacteristic c,Action<byte[]> onValue) {
        c.ValueChanged+=(s,a)=>{try{onValue(Bytes(a.CharacteristicValue));}catch(Exception){Host.Log("Invalid metadata");}};
        var status=await c.WriteClientCharacteristicConfigurationDescriptorAsync(GattClientCharacteristicConfigurationDescriptorValue.Notify);
        if(status!=GattCommunicationStatus.Success)throw new InvalidOperationException("Notifications "+status);
    }
    static int Ms(string value) {
        double seconds;
        return double.TryParse(value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out seconds)
            && seconds>0 && seconds<2147483 ? (int)(seconds*1000):0;
    }
    void Track(string text) {
        if(title==text)return;
        ++song; title=text; art=null; image=0;
    }
    readonly SemaphoreSlim attributes=new SemaphoreSlim(1,1);
    readonly int[] notifications=new int[4];
    int playbackUpdates;
    // Some players only notify on changes. Seed an already playing track
    // once, without overwriting a newer notification with an older read.
    void SeedPlayer(int before,byte[] value){
        lock(this)if(playbackUpdates==before && value.Length>0)
            Apple(new byte[]{0,1,0}.Concat(value).ToArray());
    }
    async Task ReadPlayer(GattCharacteristic attr,int rev,CancellationToken token){
        if(attr==null || token.IsCancellationRequested || rev!=bindingRevision)return;
        await attributes.WaitAsync(token);
        try{
            int before;
            lock(this){if(playbackUpdates!=0)return;before=playbackUpdates;}
            await Write(attr,0,1);
            if(token.IsCancellationRequested || rev!=bindingRevision)return;
            var read=await attr.ReadValueAsync(BluetoothCacheMode.Uncached);
            if(read.Status==GattCommunicationStatus.Success && !token.IsCancellationRequested && rev==bindingRevision)
                SeedPlayer(before,Bytes(read.Value));
        }catch(Exception){Host.Log("AMS playback snapshot unavailable");}
        finally{attributes.Release();}
    }
    async Task UpdateApple(GattCharacteristic attribute,byte[] b,CancellationToken token) {
        Apple(b);
        if(b.Length<3 || b[0]!=2 || b[1]>=4)return;
        int version=Interlocked.Increment(ref notifications[b[1]]);
        if((b[2]&1)==0 || attribute==null)return;
        // The selected attribute is shared by all reads on this service.
        await attributes.WaitAsync(token);
        try {
            await Write(attribute,b[0],b[1]);
            var result=await attribute.ReadValueAsync(BluetoothCacheMode.Uncached);
            if(result.Status==GattCommunicationStatus.Success && !token.IsCancellationRequested &&
                notifications[b[1]]==version) Apple(new byte[]{b[0],b[1],0}.Concat(Bytes(result.Value)).ToArray());
        } catch(Exception){Host.Log("Partial phone metadata");}
        finally {attributes.Release();}
    }
    void Apple(byte[] b) {
        if(b.Length<3)return;
        string value=Encoding.UTF8.GetString(b,3,b.Length-3).TrimEnd('\0');
        lock(this) {
            if(b[0]==2){
                if(b[1]==0){if(artist!=value){++song;art=null;image=0;}artist=value;}
                if(b[1]==2)Track(value);
                if(b[1]==3)duration=Ms(value);
            }
            if(b[0]==0 && b[1]==1) {
                var parts=value.Split(',');
                if(parts.Length==3){++playbackUpdates;playing=parts[0]=="1";paused=parts[0]=="0";position=Ms(parts[2]);elapsed.Restart();}
            }
        }
    }
    void Standard(int id,byte[] b) {
        lock(this) {
            if(id==0x2B97) Track(Encoding.UTF8.GetString(b).TrimEnd('\0'));
            if(id==0x2B98 && b.Length==4) duration=Math.Max(0,BitConverter.ToInt32(b,0)*10);
            if(id==0x2B99 && b.Length==4) {positionKnown=BitConverter.ToInt32(b,0)>=0;position=Math.Max(0,BitConverter.ToInt32(b,0)*10);elapsed.Restart();if(positionKnown && Writable(timeline))mask|=96;}
            if(id==0x2BA3 && b.Length>0) {position=Position();playing=b[0]==1;paused=b[0]==2;elapsed.Restart();}
        }
    }
    int Position()=>position+(playing?(int)elapsed.ElapsedMilliseconds:0);
    static async Task<GattCharacteristic> Get(GattDeviceService s,Guid id) {
        var r=await s.GetCharacteristicsForUuidAsync(id);
        return r.Status==GattCommunicationStatus.Success?r.Characteristics.FirstOrDefault():null;
    }
    static string EventName(int i)=>@"Local\GTAVI.Bluetooth."+names[i]+".1";
    bool toggle,relative,positionKnown;
    GattCharacteristic timeline;
    static bool Writable(GattCharacteristic c)=>c!=null && (c.CharacteristicProperties&
        (GattCharacteristicProperties.Write|GattCharacteristicProperties.WriteWithoutResponse))!=0;
    void Commands(byte[] b){
        lock(this){
            toggle=b.Contains((byte)2);
            mask=apple.Select((v,i)=>b.Contains(v)?1<<i:0).Sum()|(toggle?3:0);
            direct[0]=b.Contains((byte)0);direct[1]=b.Contains((byte)1);
        }
    }
    void Opcodes(uint bits){
        lock(this){
            relative=(bits&32)!=0;
            mask=((int)bits&3)|((bits&4096)!=0?4:0)|((bits&2048)!=0?8:0)|
                (relative || (Writable(timeline) && positionKnown)?96:0);
        }
    }
    static byte[] Relative(int seconds)=>new byte[]{0x10}.Concat(BitConverter.GetBytes(seconds*100)).ToArray();
    static int Seconds(Semaphore s){
        int n=0;
        while(n<120 && s.WaitOne(0))++n;
        return n==0?5:n;
    }
    byte[] Packet(ref GattCharacteristic endpoint,bool ios,int i,int seconds,bool automatic=false){
        byte[] payload;
        lock(this){
            if(i==7){ // Manual toggle follows the phone, not a local mute bit.
                if(playing)i=1;
                else if(paused)i=0;
                else if((mask&3)==1)i=0;
                else if((mask&3)==2)i=1;
                else if(!toggle)return null;
            }
            if(i!=7 && (mask&(1<<i))==0)return null;
            if(ios){
                byte op=i==7?(byte)2:apple[i];
                if(i<2 && toggle && !direct[i]){
                    if(automatic && (i==1?!playing:!paused))return null;
                    op=2;
                }
                payload=new byte[]{op};
            }else if(i==5 || i==6){
                int delta=i==5?seconds:-seconds;
                if(relative)payload=Relative(delta);
                else if(Writable(timeline) && positionKnown){
                    int target=(int)Math.Max(0L,Math.Min(duration>0?duration:Int32.MaxValue,(long)Position()+delta*1000));
                    endpoint=timeline;
                    payload=BitConverter.GetBytes(target/10);
                }else return null;
            }else if(i<standard.Length)payload=new byte[]{standard[i]};
            else return null;
        }
        return payload;
    }
    async Task Send(GattCharacteristic cmd,bool ios,int i,int seconds,bool automatic=false){
        var endpoint=cmd;
        var payload=Packet(ref endpoint,ios,i,seconds,automatic);
        if(payload==null){detail=names[i]+" unavailable";Host.Log(detail);return;}
        if(!Writable(endpoint))return;
        await Write(endpoint,payload);
        detail=names[i]+" sent";
        Host.Log(kind+" "+(automatic?"auto ":"")+detail);
    }
    readonly bool[] direct={true,true};
    async Task Service(GattDeviceService s,BluetoothLEDevice device,CancellationToken ct,int revision,bool appleOnly,HandsetRemote keys=null) {
        var command=await PrepareService(s,device,ct,revision,appleOnly);
        if(command!=null)await Drive(command,s.Uuid==ams,device,ct,revision,keys);
    }
    async Task<GattCharacteristic> PrepareService(GattDeviceService s,BluetoothLEDevice device,CancellationToken ct,int revision,bool appleOnly){
        bool ios=s.Uuid==ams;
        var cmd=await Get(s,ios?remote:Id(0x2BA4));
        ct.ThrowIfCancellationRequested();
        if(!Writable(cmd))throw new IOException("No writable control point");
        if(ios) {
            // Some players never publish an initial command list. Allow standard
            // AMS transport requests until a real capabilities update arrives.
            lock(this)mask=15;
            try{await Listen(cmd,Commands);}
            catch(Exception){
                if(appleOnly && device.ConnectionStatus!=BluetoothConnectionStatus.Connected)throw;
                Host.Log("AMS command list unavailable");
            }
            ct.ThrowIfCancellationRequested();
            if(revision!=bindingRevision)return null;
            if(device.ConnectionStatus!=BluetoothConnectionStatus.Connected)throw new IOException("Control link closed");
            try{
                var data=await Get(s,update);
                ct.ThrowIfCancellationRequested();
                if(data!=null){
                    GattCharacteristic full=null;
                    await Listen(data,b=>{var pending=UpdateApple(full,b,ct);});
                    ct.ThrowIfCancellationRequested();
                    await Write(data,0,1);
                    full=await Get(s,new Guid("C6B2F38C-23AB-46D8-A6AB-A3A870BBD5D7"));
                    await ReadPlayer(full,revision,ct);
                    ct.ThrowIfCancellationRequested();
                    await Write(data,2,0,2,3);
                }
            }catch(Exception){Host.Log("AMS metadata unavailable, retaining manual controls");}
        } else {
            foreach(int id in new[]{0x2BA3,0x2B97,0x2B98,0x2B99}) {
                ct.ThrowIfCancellationRequested();
                try{
                    var c=await Get(s,Id(id));
                    if(c==null)continue;
                    if(id==0x2B99)timeline=c;
                    if(c.CharacteristicProperties.HasFlag(GattCharacteristicProperties.Notify))await Listen(c,b=>Standard(id,b));
                    if(c.CharacteristicProperties.HasFlag(GattCharacteristicProperties.Read)){
                        var r=await c.ReadValueAsync(BluetoothCacheMode.Uncached);
                        if(r.Status==GattCommunicationStatus.Success)Standard(id,Bytes(r.Value));
                    }
                }catch(Exception){Host.Log("MCS field unavailable "+id);}
            }
            var supported=await Get(s,Id(0x2BA5));
            Opcodes(0);
            if(supported!=null){
                var r=await supported.ReadValueAsync(BluetoothCacheMode.Uncached);
                if(r.Status==GattCommunicationStatus.Success && r.Value.Length>=4)Opcodes(BitConverter.ToUInt32(Bytes(r.Value),0));
                if(supported.CharacteristicProperties.HasFlag(GattCharacteristicProperties.Notify))
                    await Listen(supported,b=>{if(b.Length>=4)Opcodes(BitConverter.ToUInt32(b,0));});
            }
        }
        ct.ThrowIfCancellationRequested();
        if(revision!=bindingRevision)return null;
        return cmd;
    }
    async Task Drive(GattCharacteristic cmd,bool ios,BluetoothLEDevice device,CancellationToken ct,int revision,HandsetRemote keys,Func<bool> handoff=null){
        ct.ThrowIfCancellationRequested();
        if(revision!=bindingRevision)return;
        using(var plus=new Semaphore(0,120,@"Local\GTAVI.Bluetooth.Forward.Seconds"))
        using(var minus=new Semaphore(0,120,@"Local\GTAVI.Bluetooth.Back.Seconds"))
        using(var signals=new GameSignals(ParentPid)){
            var events=Enumerable.Range(0,names.Length).Select(i=>new EventWaitHandle(false,EventResetMode.AutoReset,EventName(i))).ToArray();
            try {
                keyReady=keys!=null && keys.Ready;
                kind=cmd==null?"Media keys":keyReady?"Keys + AMS":ios?"AMS":"MCS";
                current=this;
                Host.Log(kind+" active, mask "+mask);
                var covers=Task.Run(()=>Covers(ct));
                var follow=new Follow();
                while(!ct.IsCancellationRequested && revision==bindingRevision && (cmd==null || device.ConnectionStatus==BluetoothConnectionStatus.Connected)) {
                    if(handoff!=null && handoff())break;
                    if(keys!=null){
                        keyReady=keys.Ready;
                        advert=keys.Advertising;
                        if(!keyReady && cmd==null)break;
                        kind=cmd==null?"Media keys":keyReady?"Keys + AMS":"AMS";
                    }
                    int ix=Array.FindIndex(events,e=>e.WaitOne(0));
                    bool manual=ix>=0, pauseOnly=false;
                    if(manual)follow.Cancel();
                    else lock(this){
                        pauseOnly=keyReady && !playing && !paused;
                        ix=signals.Poll(follow,playing,paused,mask,song,pauseOnly);
                        game=signals.Status;
                    }
                    if(ix>=0 && !ct.IsCancellationRequested && revision==bindingRevision){
                        int seconds=ix==5?Seconds(plus):ix==6?Seconds(minus):0;
                        try{
                            bool supported;
                            lock(this)supported=cmd!=null && (ix==7?(mask&3)!=0:(mask&(1<<ix))!=0);
                            if(RouteKey(keyReady && (pauseOnly || !supported),!manual,ix)){
                                await keys.SendKey(ix,ct);
                                detail=names[ix]+" key sent";
                                Host.Log(detail);
                            } else if(cmd!=null)await Send(cmd,ios,ix,seconds,!manual);
                        }
                        catch(Exception ex){
                            follow.Cancel();
                            detail=names[ix]+" rejected";
                            Host.Log(kind+" "+detail+" "+ex.Message);
                        }
                    }
                    await Task.Delay(60,ct);
                }
            } finally {
                foreach(var e in events)e.Dispose();
                Interlocked.CompareExchange(ref current,new Media(),this);
            }
        }
    }
    async Task Covers(CancellationToken ct) {
        // Windows thumbnails only. Never send the user's listening history to a lookup service.
        try {
            var manager=await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            while(!ct.IsCancellationRequested && current==this) {
                await Task.Delay(3500,ct);
                string t,a;
                lock(this){if(art!=null || title=="" || artist=="")continue;t=title;a=artist;}
                IRandomAccessStreamReference match=null;
                int count=0;
                foreach(var session in manager.GetSessions()){
                    var p=await session.TryGetMediaPropertiesAsync();
                    if(p!=null && string.Equals(t,p.Title,StringComparison.OrdinalIgnoreCase) && string.Equals(a,p.Artist,StringComparison.OrdinalIgnoreCase)){
                        match=p.Thumbnail; count++;
                    }
                }
                if(count!=1 || match==null)continue;
                using(var stream=await match.OpenReadAsync()) {
                    if(stream.Size<12 || stream.Size>520000)continue;
                    using(var reader=new DataReader(stream)){
                        uint size=(uint)stream.Size;
                        if(await reader.LoadAsync(size)!=size)continue;
                        var bytes=new byte[size];reader.ReadBytes(bytes);
                        lock(this)if(title==t && artist==a){art=bytes;image=Interlocked.Increment(ref artId);}
                    }
                }
            }
        } catch(Exception){ /* audio and controls remain independent */ }
    }
    static void Put(MemoryMappedViewAccessor v,int offset,string s) {
        var b=Encoding.UTF8.GetBytes(s);
        int n=Math.Min(255,b.Length);
        while(n>0 && n<b.Length && (b[n]&192)==128)--n;
        if(n>0)v.WriteArray(offset,b,0,n);
        v.Write(offset+n,(byte)0);
    }
    public static async Task Publish(Func<string> state,CancellationToken token) {
        using(var gate=new Mutex(false,@"Local\GTAVI.Bluetooth.MetaGate.2"))
        using(var f=MemoryMappedFile.CreateOrOpen(@"Local\GTAVI.Bluetooth.Info.2",524288))
        using(var v=f.CreateViewAccessor()){
            int last=-1;
            while(!token.IsCancellationRequested){
                await Task.Delay(300,token);
                try {if(!gate.WaitOne(5))continue;} catch(AbandonedMutexException){}
                try {
                    var m=current;
                    lock(m) {
                        v.Write(0,0x32495442);v.Write(4,m.Capabilities);v.Write(8,m.duration);v.Write(12,m.Position());
                        v.Write(16,m.image);v.Write(20,m.art==null?0:m.art.Length);v.Write(24,Clock());
                        var label=state();
                        Put(v,32,label+(label.StartsWith("Connected: ")?" | "+Summary:""));Put(v,288,m.title);Put(v,544,m.artist);
                        if(m.art!=null && m.image!=last)v.WriteArray(800,m.art,0,m.art.Length);
                        last=m.image;
                    }
                } finally {gate.ReleaseMutex();}
            }
        }
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll",EntryPoint="GetTickCount64")]static extern ulong Clock();
    internal static int CheckReader(string reader) {
        current=new Media{title="Test",artist="Artist",duration=90000,position=32500,mask=15,image=7,art=new byte[]{1,2,123}};
        using(var cts=new CancellationTokenSource()){
            var publisher=Task.Run(()=>Publish(()=>"Fixture",cts.Token));
            using(var toggle=new EventWaitHandle(false,EventResetMode.AutoReset,EventName(7)))
            using(var next=new EventWaitHandle(false,EventResetMode.AutoReset,EventName(2)))
            using(var back=new EventWaitHandle(false,EventResetMode.AutoReset,EventName(6)))
            using(var seconds=new Semaphore(0,120,@"Local\GTAVI.Bluetooth.Back.Seconds"))
            using(var process=Process.Start(new ProcessStartInfo(reader,"meta"){UseShellExecute=false})){
                if(!process.WaitForExit(8000))return 9;
                cts.Cancel();
                if(process.ExitCode==0 && (!toggle.WaitOne(0) || !next.WaitOne(0) || !back.WaitOne(0) || Seconds(seconds)!=13))return 17;
                return process.ExitCode;
            }
        }
    }
    internal static void Test() {
        TestPhoneSelection();
        TestResume();
        TestRemoteService().GetAwaiter().GetResult();
        HandsetRemote.Test().GetAwaiter().GetResult();
        Follow.Test();
        var seed=new Media();
        seed.SeedPlayer(0,Encoding.UTF8.GetBytes("1,1.0,33.5"));
        if(!seed.playing || seed.position!=33500)throw new Exception("Initial AMS read");
        seed.Apple(new byte[]{0,1,0,48,44,48,44,49});
        seed.SeedPlayer(0,Encoding.UTF8.GetBytes("1,1,33"));
        if(!seed.paused || seed.playing)throw new Exception("Stale AMS snapshot");
        var remoteTest=new Media();
        remoteTest.Commands(new byte[]{2,3,4,9,10});
        if(remoteTest.mask!=111 || !remoteTest.toggle || remoteTest.direct[1])throw new Exception("Toggle-only AMS");
        GattCharacteristic target=null;
        if(remoteTest.Packet(ref target,true,7,0)[0]!=2 || remoteTest.Packet(ref target,true,2,0)[0]!=3 ||
           remoteTest.Packet(ref target,true,3,0)[0]!=4 || remoteTest.Packet(ref target,true,5,5)[0]!=9 ||
           remoteTest.Packet(ref target,true,6,5)[0]!=10)throw new Exception("AMS packets");
        remoteTest.Commands(new byte[]{1,3});
        if(remoteTest.mask!=6 || remoteTest.toggle)throw new Exception("Dynamic AMS");
        remoteTest.Opcodes(0x1823);
        if(remoteTest.mask!=111 || !Relative(-5).SequenceEqual(new byte[]{16,12,254,255,255}) ||
           !Relative(12).SequenceEqual(new byte[]{16,176,4,0,0}))throw new Exception("MCS offset");
        if(remoteTest.Packet(ref target,false,2,0)[0]!=49 || remoteTest.Packet(ref target,false,3,0)[0]!=48 ||
           !remoteTest.Packet(ref target,false,6,5).SequenceEqual(Relative(-5)))throw new Exception("MCS packets");
        remoteTest.Commands(new byte[]{0,1,3,4});
        if(!SameName("Amir’s iPhone ", "Amir's iPhone") || SameName("Phone","Other Phone"))throw new Exception("Name");
        remoteTest.Apple(new byte[]{0,1,0,49,44,49,44,49});
        if(!remoteTest.playing || remoteTest.paused || remoteTest.Packet(ref target,true,7,0)[0]!=1)throw new Exception("Playing");
        remoteTest.Apple(new byte[]{0,1,0,48,44,48,44,49});
        if(remoteTest.playing || !remoteTest.paused || remoteTest.Packet(ref target,true,7,0)[0]!=0)throw new Exception("Paused");
        var m=new Media();
        m.Apple(new byte[]{2,2,0,65});m.Apple(new byte[]{2,3,0,49,46,53});m.Apple(new byte[0]);
        if(m.title!="A" || m.duration!=1500)throw new Exception();
        m.Standard(0x2B99,BitConverter.GetBytes(25));
        if(m.Position()!=250 || Id(0x1848).ToString()!="00001848-0000-1000-8000-00805f9b34fb")throw new Exception();
    }
}
}
