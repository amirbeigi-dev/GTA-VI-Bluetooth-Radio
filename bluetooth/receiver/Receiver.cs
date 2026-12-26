// SPDX-License-Identifier: GPL-3.0-or-later
// Windows PowerShell 5.1 / .NET Framework, C# 5 compatible.
using System;
using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;

namespace BTRadio {
[ComImport, Guid("bcde0395-e52f-467c-8e3d-c4579291692e")] class MM {}
[ComImport, Guid("a95664d2-9614-4f35-a746-de8db63617e6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Devices {
    void EnumAudioEndpoints(int flow,uint mask,out DeviceList list);
    void GetDefaultAudioEndpoint();
    void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id,out Device device);
}
[ComImport, Guid("0bd7a1be-7a1a-44db-8397-cc5392387b5e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface DeviceList { void Count(out uint count); void Item(uint index,out Device d); }
[ComImport, Guid("d666063f-1587-4e43-81f1-b948e807363f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Device {
    void Activate(ref Guid id,uint cls,IntPtr param,[MarshalAs(UnmanagedType.IUnknown)] out object obj);
}
[ComImport, Guid("2a07407e-6497-4a18-9787-32f79bd0d98f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Topology { void Count(); void ConnectorAt(uint index,out Connector c); }
[ComImport, Guid("9c2c4058-23f5-41de-877a-df3af236a09e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Connector {
    void Type(); void Flow(); void Connect(); void Disconnect(); void Connected(); void Other(); void OtherId();
    void DeviceId([MarshalAs(UnmanagedType.LPWStr)] out string id);
}
[ComImport, Guid("77aa99a0-1bd6-484f-8bc7-2c654c9a9b6f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Manager { void Control(); void Volume(); void Sessions(out SessionList list); }
[ComImport, Guid("e2f5bb11-0570-40ca-acdd-3aa01277dee8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface SessionList {
    void Count(out int count);
    void Item(int index,[MarshalAs(UnmanagedType.IUnknown)] out object session);
}
[ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Session {
    void State(out int state); void Name(); void SetName(); void Icon(); void SetIcon();
    void Group(); void SetGroup(); void Register(); void Unregister();
    void Identifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
}
[ComImport, Guid("87ce5498-68d6-44e5-9215-6da47ef883d8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Volume {
    void SetLevel(); void Level(out float volume);
    void Mute([MarshalAs(UnmanagedType.Bool)] bool mute,IntPtr context);
    void Muted([MarshalAs(UnmanagedType.Bool)] out bool mute);
}
[StructLayout(LayoutKind.Sequential,Pack=2)]
struct Format { public ushort tag,channels; public uint rate,bytes; public ushort block,bits,extra; }
[ComImport, Guid("1cb9ad4c-dbfa-4c32-b178-c2f568a703b2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Client {
    void Init(int mode,uint flags,long duration,long period,ref Format format,IntPtr session);
    void Size(out uint frames); void Latency(); void Padding(out uint queued); void Supported(); void Mix(); void Period();
    void Start(); void Stop(); void Reset(); void Event(IntPtr signal);
    void Service(ref Guid id,[MarshalAs(UnmanagedType.IUnknown)] out object result);
}
[ComImport, Guid("c8adbd64-e71e-48a0-a4de-185c395cd317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Capture {
    void Buffer(out IntPtr data,out uint frames,out uint flags,out ulong position,IntPtr qpc);
    void Release(uint frames); void Next(out uint frames);
}

[ComImport, Guid("f294acfc-3146-4483-a7bf-addca7c260e2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Render {
    void Buffer(uint frames,out IntPtr data);
    void Release(uint frames,uint flags);
}

// Keep the driver flag separate from stream-position evidence. Some A2DP
// drivers flag every block even when positions advance by exactly its size.
public sealed class PacketStats {
    public long Packets, Frames, Flagged, BadTimestamp, PositionGaps, GapFrames,
                Backwards, SilentFrames, FullScaleSamples, SmoothedEdges, MaxReadIntervalMs;
    long lastMs;
    ulong expected;
    bool valid;
    int left, right;
    bool silentBefore;
    public void Analyze(short[] pcm,int n,uint flags,ulong position,long ms,bool condition) {
        if (n==0) return;
        if (Packets>0) MaxReadIntervalMs=Math.Max(MaxReadIntervalMs,ms-lastMs);
        lastMs=ms;
        Packets++; Frames+=n;
        if ((flags&1)!=0) Flagged++;
        if ((flags&2)!=0) SilentFrames+=n;
        bool good=(flags&4)==0;
        if (!good) BadTimestamp++;
        bool gap=good && valid && position>expected;
        if (gap) {
            PositionGaps++;
            GapFrames+=(long)Math.Min(position-expected,(ulong)Int32.MaxValue);
        } else if (good && valid && position<expected) Backwards++;
        expected=position+(ulong)n;
        valid=good;
        for(int k=0;k<2*n;k++)
            if (pcm[k]==short.MinValue || pcm[k]==short.MaxValue) FullScaleSamples++;
        // Never fade merely because the driver flagged a packet. Ease an
        // abrupt jump across a measured gap over at most one millisecond.
        if (condition && gap && !silentBefore && n>=48 && (flags&3)==1 &&
            Math.Max(Math.Abs(pcm[0]-left),Math.Abs(pcm[1]-right))>=2048) {
            for(int i=0;i<48;i++) {
                pcm[2*i]=(short)((left*(47-i)+pcm[2*i]*(i+1))/48);
                pcm[2*i+1]=(short)((right*(47-i)+pcm[2*i+1]*(i+1))/48);
            }
            SmoothedEdges++;
        }
        // De-click both sides of a driver-reported silent block, including
        // devices with unusable sample positions. Never alter clean blocks.
        bool silent=(flags&2)!=0;
        if(condition && Packets>1 && silent!=silentBefore) {
            int length=Math.Min(96,n);
            for(int j=0;j<length;j++){
                int fade=length-1-j;
                pcm[2*j]=(short)((left*fade+pcm[2*j]*(j+1))/length);
                pcm[2*j+1]=(short)((right*fade+pcm[2*j+1]*(j+1))/length);
            }
            SmoothedEdges++;
        }
        silentBefore=silent;
        left=pcm[2*n-2]; right=pcm[2*n-1];
    }
    internal static void Test() {
        var s=new PacketStats();
        var pcm=new short[960];
        for (int i=0;i<701;i++) {
            pcm[0]=9000;
            s.Analyze(pcm,480,1,(ulong)i*480,i*10,true);
            if (pcm[0]!=9000) throw new Exception("False positive on continuous PCM");
        }
        if (s.Flagged!=701 || s.PositionGaps!=0 || s.SmoothedEdges!=0) throw new Exception("Flag counts");
        for(int i=0;i<960;i+=2) { pcm[i]=9600; pcm[i+1]=-9600; }
        s.Analyze(pcm,480,1,702*480,7020,true);
        if (s.GapFrames!=480 || s.SmoothedEdges!=1 || pcm[0]!=200 || pcm[1]!=-200 ||
            pcm[94]!=9600 || pcm[95]!=-9600) throw new Exception("Gap ramp");
        s.Analyze(pcm,480,5,0,7030,true);
        s.Analyze(pcm,480,1,704*480,7040,true);
        Array.Clear(pcm,0,pcm.Length);
        s.Analyze(pcm,480,2,705*480,7050,true);
        if(pcm[0]!=9500 || pcm[1]!=-9500 || pcm[190]!=0) throw new Exception("Silence ramp");
        for(int j=0;j<960;j++)pcm[j]=9600;
        s.Analyze(pcm,480,0,706*480,7060,true);
        if(pcm[0]!=100 || pcm[190]!=9600 || pcm[959]!=9600)throw new Exception("Resume ramp");
        if (s.PositionGaps!=1 || s.BadTimestamp!=1 || s.Backwards!=0) throw new Exception("Timestamp reset");
    }
}

// Temporary listening test only. Use the render endpoint already carrying
// the phone's audio. No change to the default output or master volume.
sealed class Preview : IDisposable {
    readonly Client client;
    readonly Render sink;
    readonly uint capacity, target;
    readonly float gain;
    readonly Receiver owner;
    bool started;
    int ramp;
    public Preview(Device endpoint,float volume,Receiver receiver) {
        owner=receiver;
        gain=Math.Max(0f,Math.Min(1f,volume));
        client=Receiver.Interface<Client>(endpoint);
        var format=Receiver.Stereo();
        client.Init(0,0x88000000u,3000000,0,ref format,IntPtr.Zero);
        client.Size(out capacity);
        if (capacity<1920) throw new Exception("Output buffer too small");
        target=Math.Min(7680u,capacity*2/3);
        owner.PrefillFrames=target;
        object service; Guid id=typeof(Render).GUID;
        client.Service(ref id,out service);
        sink=(Render)service;
    }
    public void Push(short[] pcm,int n,long remainingMs) {
        uint used;
        client.Padding(out used);
        if (started && used==0) {
            owner.OutputStarves++;
            client.Stop();
            started=false;
            ramp=0;
        }
        if ((uint)n>capacity-used) {
            owner.OutputDrops+=n;
            return;
        }
        for (int i=0;i<n;i++) {
            // Short fades on startup and end. Match the direct session level.
            if(ramp<1440) ramp++;
            float mult=gain*Math.Min(1f,Math.Max(0f,Math.Min(ramp,remainingMs*48-i)/1440f));
            pcm[i*2]=(short)(pcm[i*2]*mult);
            pcm[i*2+1]=(short)(pcm[i*2+1]*mult);
        }
        IntPtr dest;
        sink.Buffer((uint)n,out dest);
        try { Marshal.Copy(pcm,0,dest,n*2); }
        finally { sink.Release((uint)n,0); }
        owner.RenderFrames+=n;
        if (!started && used+n>=target) {
            client.Start();
            started=true;
            owner.RenderStarts++;
        }
    }
    public void Drain() {
        if (!started) return;
        var timer=Stopwatch.StartNew();
        while(timer.ElapsedMilliseconds<400) {
            uint used; client.Padding(out used);
            if(used==0) break;
            Thread.Sleep(5);
        }
    }
    public void Dispose() { if(started) client.Stop(); }
}

sealed class Bridge : IDisposable {
    [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
    readonly Mutex gate;
    readonly MemoryMappedFile file;
    readonly MemoryMappedViewAccessor view;
    readonly uint generation = (uint)(Guid.NewGuid().GetHashCode() | 1);
    long written;
    public Bridge() {
        SecurityIdentifier user = WindowsIdentity.GetCurrent().User;
        var rights = new MemoryMappedFileSecurity();
        rights.AddAccessRule(new AccessRule<MemoryMappedFileRights>(user,MemoryMappedFileRights.FullControl,AccessControlType.Allow));
        var mutexRights = new MutexSecurity();
        mutexRights.AddAccessRule(new MutexAccessRule(user,MutexRights.FullControl,AccessControlType.Allow));
        bool fresh;
        gate = new Mutex(false,@"Local\GTAVI.Bluetooth.Gate.1",out fresh,mutexRights);
        file = MemoryMappedFile.CreateNew(@"Local\GTAVI.Bluetooth.PCM.1",192032,MemoryMappedFileAccess.ReadWrite,
            MemoryMappedFileOptions.None,rights,System.IO.HandleInheritability.None);
        view = file.CreateViewAccessor();
    }
    bool Lock() { try { return gate.WaitOne(15); } catch (AbandonedMutexException) { return true; } }
    public void Write(short[] pcm,int n) {
        if (n < 1 || n > 48000 || !Lock()) return;
        try {
            int pos = (int)(written % 48000), first = Math.Min(n,48000-pos);
            view.WriteArray<short>(32+pos*4,pcm,0,2*first);
            if (first < n) view.WriteArray<short>(32,pcm,2*first,2*(n-first));
            written += n;
            view.Write(0,0x31525442); view.Write(4,generation);
            view.Write(8,written); view.Write(16,GetTickCount64()); view.Write(24,1);
        } finally { gate.ReleaseMutex(); }
    }
    public void Dispose() {
        if (Lock()) {
            try { view.Write(24,0); } finally { gate.ReleaseMutex(); }
        }
        view.Dispose(); file.Dispose(); gate.Dispose();
    }
}
public sealed class Receiver {
    Device mic, renderEndpoint; Volume output; Session tracked;
    public string Stage = "IDENTIFY";
    public int BeforePeak, MutedPeak;
    public long BeforeFrames, MutedFrames;
    public bool Restored, VerifiedMute;
    public int Matched, Candidates, Discontinuities;
    public string Detail = "";
    public PacketStats Direct=new PacketStats(), Isolated=new PacketStats(), Stream=new PacketStats();
    public long RenderFrames, OutputStarves, OutputDrops, PrefillFrames, RenderStarts;
    public uint CaptureCapacity;
    internal static Format Stereo() {
        return new Format { tag=1,channels=2,rate=48000,bytes=192000,block=4,bits=16 };
    }
    internal static T Interface<T>(Device d) where T : class {
        Guid g=typeof(T).GUID; object obj;
        d.Activate(ref g,23,IntPtr.Zero,out obj); return (T)obj;
    }
    public static void SelfTest() {
        PacketStats.Test();
        if (Marshal.SizeOf(typeof(Format))!=18) throw new Exception("WAVEFORMATEX size");
        using (var b = new Bridge()) {
            short[] p = new short[960]; p[0] = 132; p[1] = -65;
            for(int i=0;i<101;i++) b.Write(p,480);
            using(var f=MemoryMappedFile.OpenExisting(@"Local\GTAVI.Bluetooth.PCM.1",MemoryMappedFileRights.Read))
            using(var v=f.CreateViewAccessor(0,0,MemoryMappedFileAccess.Read)) {
                if(v.ReadInt32(0)!=0x31525442 || v.ReadInt64(8)!=48480 || v.ReadInt16(32)!=132 ||
                    v.ReadInt16(34)!=-65 || v.ReadInt32(24)!=1) throw new Exception("PCM contract failed");
            }
        }
    }
    bool Find(string phoneId) {
        if (String.IsNullOrWhiteSpace(phoneId)) return false;
        var devices=(Devices)new MM(); DeviceList all; uint count;
        devices.EnumAudioEndpoints(0,1,out all); all.Count(out count);
        Candidates=Matched=0;
        for(uint i=0;i<count;i++) {
            try {
                Device d; all.Item(i,out d); SessionList sessions; int size;
                Interface<Manager>(d).Sessions(out sessions); sessions.Count(out size);
                for(int j=0;j<size;j++) {
                    try {
                        object o; sessions.Item(j,out o); Session s=(Session)o;
                        string id; s.Identifier(out id);
                        int cut=id.LastIndexOf("%b{",StringComparison.OrdinalIgnoreCase);
                        Guid uid;
                        if(cut<0 || !Guid.TryParseExact(id.Substring(cut+2),"B",out uid)) continue;
                        Candidates++;
                        Device capture; devices.GetDevice("{0.0.1.00000000}."+uid.ToString("B"),out capture);
                        Connector c; string path; Interface<Topology>(capture).ConnectorAt(0,out c); c.DeviceId(out path);
                        if (String.IsNullOrEmpty(path) || !path.EndsWith(phoneId,StringComparison.OrdinalIgnoreCase)) continue;
                        int state; s.State(out state); if (state==2) continue;
                        output=(Volume)o; tracked=s; mic=capture; renderEndpoint=d; Matched++;
                    } catch(COMException ex) { Detail=ex.ErrorCode.ToString("X8"); }
                }
            } catch(COMException ex) { Detail=ex.ErrorCode.ToString("X8"); }
        }
        if (Matched==1) Detail=""; // Ignore unrelated endpoints that failed lookup.
        return Matched==1;
    }
    AutoResetEvent packet;
    public Func<bool> StopRequested;
    public Action<long,long,long> Progress;
    bool Quit() {
        if(StopRequested!=null) return StopRequested();
        return !Console.IsInputRedirected && Console.KeyAvailable && Console.ReadKey(true).Key==ConsoleKey.Q;
    }
    void Measure(Capture input,int ms,bool muted,Bridge bridge,Preview preview=null) {
        var timer=Stopwatch.StartNew(); var samples=new short[96000];
        bool forwarding=bridge!=null || preview!=null;
        var stats=forwarding ? Stream : (muted ? Isolated : Direct);
        long nextCheck=0,nextReport=0;
        while(timer.ElapsedMilliseconds<ms) {
            if(Quit()) throw new OperationCanceledException();
            if(muted && timer.ElapsedMilliseconds>=nextCheck) {
                nextCheck=timer.ElapsedMilliseconds+40;
                bool state; output.Muted(out state); int sessionState; tracked.State(out sessionState);
                if(!state || sessionState==2) throw new Exception("Session changed. Reconnect the phone.");
            }
            if(Progress!=null && timer.ElapsedMilliseconds>=nextReport) {
                nextReport=timer.ElapsedMilliseconds+500;
                Progress(stats.Frames,stats.MaxReadIntervalMs,stats.SilentFrames);
            }
            uint n; input.Next(out n);
            if(n==0) {
                if(packet==null) Thread.Sleep(2);
                else packet.WaitOne(20); // also drain on timeout for drivers that miss callbacks
                continue;
            }
            IntPtr p; uint flags;
            ulong position;
            input.Buffer(out p,out n,out flags,out position,IntPtr.Zero);
            try {
                if(n>48000) throw new Exception("Unexpected WASAPI packet");
                if((flags&1)!=0) Discontinuities++;
                if((flags&2)!=0) Array.Clear(samples,0,(int)n*2);
                else Marshal.Copy(p,samples,0,(int)n*2);
            } finally { input.Release(n); }
            if (n==0) continue;
            stats.Analyze(samples,(int)n,flags,position,timer.ElapsedMilliseconds,forwarding);
            if(preview!=null) { preview.Push(samples,(int)n,ms-timer.ElapsedMilliseconds); continue; }
            if(bridge!=null) { bridge.Write(samples,(int)n); continue; }
            // Ignore audio queued before a mute transition.
            if(timer.ElapsedMilliseconds<400) continue;
            int peak=0;
            for(int i=0;i<n*2;i++) peak=Math.Max(peak,Math.Abs((int)samples[i]));
            if(muted) { MutedPeak=Math.Max(MutedPeak,peak); MutedFrames+=n; }
            else { BeforePeak=Math.Max(BeforePeak,peak); BeforeFrames+=n; }
        }
    }
    public string Run(string deviceId,bool live,bool compare) {
        try { return CaptureSession(deviceId,live,compare); }
        finally { if(packet!=null) {packet.Dispose(); packet=null;} }
    }
    string CaptureSession(string deviceId,bool live,bool compare) {
        var timer=Stopwatch.StartNew();
        while(!Find(deviceId)) {
            if(StopRequested!=null && Quit()) throw new OperationCanceledException();
            if(timer.ElapsedMilliseconds>10000) return Matched>1?"AMBIGUOUS":"NO_ENDPOINT";
            Thread.Sleep(400);
        }
        Stage="OPEN_PCM";
        var audio=Interface<Client>(mic);
        var format=Stereo();
        if(StopRequested!=null){
            packet=new AutoResetEvent(false);
            try {
                audio.Init(0,0x88040000u,4000000,0,ref format,IntPtr.Zero);
                audio.Event(packet.SafeWaitHandle.DangerousGetHandle());
            } catch(COMException) {
                packet.Dispose(); packet=null;
                audio=Interface<Client>(mic);
                audio.Init(0,0x88000000u,2500000,0,ref format,IntPtr.Zero);
            }
        } else audio.Init(0,0x88000000u,2500000,0,ref format,IntPtr.Zero);
        audio.Size(out CaptureCapacity);
        object service; Guid cid=typeof(Capture).GUID; audio.Service(ref cid,out service);
        Capture input=(Capture)service;
        bool original; output.Muted(out original);
        if(original && StopRequested==null) return "ALREADY_MUTED";
        Preview monitor=null;
        if(compare) {
            Stage="OPEN_PREVIEW";
            float volume; output.Level(out volume);
            monitor=new Preview(renderEndpoint,volume,this);
        }
        audio.Start();
        bool changed=false;
        try {
            if(StopRequested!=null) {
                if(!original) { output.Mute(true,IntPtr.Zero); changed=true; }
                output.Muted(out VerifiedMute);
                if(!VerifiedMute) return "MUTE_FAILED";
                Stage="LIVE";
                using(var bridge=new Bridge()) Measure(input,Int32.MaxValue,true,bridge);
                return "ENDED";
            }
            Stage="BASELINE";
            Console.WriteLine(compare ? "A | Direct Windows audio for 10 seconds" : "Keep playing on the phone. Checking the input for 3 seconds...");
            Measure(input,compare?10000:3000,false,null);
            if(BeforeFrames<48000 || BeforePeak<32) return "NO_BASELINE";
            Stage="MUTE";
            Console.WriteLine("The direct phone audio should now go quiet for 4 seconds.");
            output.Mute(true,IntPtr.Zero); changed=true;
            output.Muted(out VerifiedMute); if(!VerifiedMute) return "MUTE_FAILED";
            Stage="ISOLATION";
            Measure(input,4000,true,null);
            if(MutedFrames<96000 || MutedPeak<32) return "NO_MUTED_PCM";
            if(compare) {
                Stage="BUFFERED";
                Console.WriteLine("B | Buffered playback for 15 seconds. Listen for crackling.");
                using(monitor) {
                    Measure(input,15000,true,null,monitor);
                    monitor.Drain();
                }
                if(RenderStarts==0 || RenderFrames<480000) return "NO_PREVIEW";
                Stage="DONE";
                return "COMPARED";
            }
            if(live) {
                Stage="LIVE";
                using(var bridge=new Bridge()) {
                    Console.WriteLine("Live. Select Bluetooth in the radio wheel. Press Q here to stop.");
                    Measure(input,Int32.MaxValue,true,bridge);
                }
            }
            Stage="DONE"; return "PCM_OK";
        } finally {
            try {
                if(changed) {
                    output.Mute(original,IntPtr.Zero);
                    bool check; output.Muted(out check); Restored=(check==original);
                }
            } finally { audio.Stop(); }
        }
    }
}
}
