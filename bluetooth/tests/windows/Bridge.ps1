# SPDX-License-Identifier: GPL-3.0-or-later
# CI only. Run in a fresh Windows session without a receiver or game.
param([Parameter(Mandatory=$true)][string]$Reader)
$ErrorActionPreference = 'Stop'
$source = Get-Content -LiteralPath "$PSScriptRoot/../../receiver/Receiver.cs" -Raw
# Compile the test and internal producer in one assembly. Do not modify the producer.
$source += @'

namespace BTRadio {
    // Exercise Preview with no physical endpoints or speaker output on the runner.
    sealed class TestEndpoint : Device, Client, Render {
        public uint queued;
        bool playing;
        IntPtr buffer;
        public short first, last;
        public void Activate(ref Guid id,uint cls,IntPtr param,out object obj) { obj=this; }
        public void Service(ref Guid id,out object obj) { obj=this; }
        public void Init(int mode,uint flags,long duration,long period,ref Format format,IntPtr session) {
            if(format.channels!=2 || format.rate!=48000 || format.bits!=16) throw new Exception("PCM format");
        }
        public void Size(out uint frames) { frames=14400; }
        public void Padding(out uint frames) { frames=queued; }
        public void Start() { if(playing) throw new Exception("Already started"); playing=true; }
        public void Stop() { if(!playing) throw new Exception("Already stopped"); playing=false; }
        public void Latency() {} public void Supported() {} public void Mix() {}
        public void Period() {} public void Reset() {} public void Event(IntPtr signal) {}
        public void Buffer(uint frames,out IntPtr data) {
            if (queued+frames>14400) throw new Exception("Buffer overrun");
            data=buffer=Marshal.AllocHGlobal((int)frames*4);
        }
        public void Release(uint frames,uint flags) {
            first=Marshal.ReadInt16(buffer);
            last=Marshal.ReadInt16(buffer,(int)frames*4-2);
            Marshal.FreeHGlobal(buffer);
            queued+=frames;
        }
        public static void Check() {
            var d=new TestEndpoint();
            var r=new Receiver();
            using (var preview=new Preview(d,0.5f,r)) {
                short[] pcm=new short[960];
                for(int block=1;block<=16;block++) {
                    for(int j=0;j<pcm.Length;j++) pcm[j]=10000;
                    preview.Push(pcm,480,2000);
                    if (block==1 && d.first>5) throw new Exception("No startup ramp");
                    if (d.playing!=(block==16)) throw new Exception("Prefill start");
                }
                if(d.last!=5000 || r.RenderFrames!=7680) throw new Exception("Volume match");
                d.queued=14400;
                preview.Push(pcm,480,1000);
                if(r.OutputDrops!=480) throw new Exception("Overflow accounting");
                d.queued=0;
                preview.Push(pcm,480,1000);
                if(d.playing || r.OutputStarves!=1) throw new Exception("Starve recovery");
                for(int b=0;b<15;b++) preview.Push(pcm,480,500);
                if(!d.playing || r.RenderStarts!=2) throw new Exception("Prefill restart");
                preview.Push(pcm,480,0);
                if(d.last!=0) throw new Exception("No end ramp");
            }
            if(d.playing) throw new Exception("Preview still running");
            Console.WriteLine("PASS: preview prefill, fades, level, overflow and starvation recovery");
        }
    }
    public static class BridgeContract {
        public static void Run(string reader) {
            TestEndpoint.Check();
            using (var ack = new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\GTAVI.Bluetooth.TestRead.1"))
            using (var process = new Process()) {
                process.StartInfo.FileName = reader;
                process.StartInfo.UseShellExecute = false;
                using (var bridge = new Bridge()) {
                    short[] pcm = new short[960];
                    for (int i=0; i<480; ++i) {
                        pcm[2*i]=(short)(1+i);
                        pcm[2*i+1]=(short)(-1-i);
                    }
                    for (int n=0; n<101; ++n) bridge.Write(pcm,480);
                    if (!process.Start()) throw new Exception("Reader launch failed");
                    var timer = Stopwatch.StartNew();
                    while (!ack.WaitOne(50) && !process.HasExited && timer.ElapsedMilliseconds<6000) {
                        bridge.Write(pcm,480);
                    }
                }
                if (!process.WaitForExit(8500)) throw new Exception("Reader timeout");
                if (process.ExitCode!=0) throw new Exception("Native reader exit "+process.ExitCode);
                if (!ack.WaitOne(0)) throw new Exception("No acknowledgment");
            }
        }
    }
}
'@
Add-Type -TypeDefinition $source -ReferencedAssemblies 'System.dll','System.Core.dll'
[BTRadio.BridgeContract]::Run((Resolve-Path -LiteralPath $Reader).Path)
