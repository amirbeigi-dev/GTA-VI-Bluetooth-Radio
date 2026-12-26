// SPDX-License-Identifier: GPL-3.0-or-later
using System;

using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Windows.Devices.Enumeration;
using Windows.Media.Audio;

namespace BTRadio {
static class Host {
    [DllImport("avrt.dll", CharSet=CharSet.Unicode)]
    static extern IntPtr AvSetMmThreadCharacteristics(string task,ref uint index);
    [DllImport("avrt.dll")] static extern bool AvRevertMmThreadCharacteristics(IntPtr handle);
    static readonly string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GTAVIBluetoothRadio");
    static string Pref=>Path.Combine(home,"phone.txt");
    static volatile string status="Starting", detail="", choice="";
    static volatile bool suspended;
    static volatile DeviceInformation activePhone;
    static async Task RefreshPhones() {
        while(!stop) {
            try {phones=(await DeviceInformation.FindAllAsync(AudioPlaybackConnection.GetDeviceSelector())).ToArray();}
            catch(Exception) {Log("Cannot refresh paired phones");}
            await Task.Delay(8000);
        }
    }
    static volatile DeviceInformation[] phones=new DeviceInformation[0];
    static volatile bool stop;
    static int revision;
    static readonly CancellationTokenSource end=new CancellationTokenSource();
    static readonly object logLock=new object();
    internal static void Log(string s) {
        lock(logLock) try {
            string file=Path.Combine(home,"radio.log");
            if(File.Exists(file) && new FileInfo(file).Length>262144) File.Copy(file,file+".old",true);
            if(File.Exists(file) && new FileInfo(file).Length>262144) File.Delete(file);
            File.AppendAllText(file,DateTime.Now.ToString("s")+" "+s+Environment.NewLine);
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
    }
    static DeviceInformation Select(DeviceInformation[] list) {
        string saved=choice;
        return saved.Length==0 ? (list.Length==1?list[0]:null) : list.FirstOrDefault(p=>p.Id==saved);
    }
    internal sealed class Watchdog {
        long last=-1, since;
        public bool Check(long frames,long ms,bool playing) {
            if(frames!=last || !playing) { last=frames; since=ms; }
            return playing && ms-since>=7500;
        }
    }
    static async Task TimeoutAfter(this Task task,int ms) {
        if(await Task.WhenAny(task,Task.Delay(ms))!=task)throw new TimeoutException();
        await task;
    }
    static async Task<T> TimeoutAfter<T>(this Task<T> task,int ms) {
        await ((Task)task).TimeoutAfter(ms);
        return await task;
    }
    static async Task Connect() {
        int delay=1500;
        while(!stop) {
            if(suspended){status="Disconnected";await Task.Delay(300);continue;}
            int rev=revision;
            try {
                phones=(await DeviceInformation.FindAllAsync(AudioPlaybackConnection.GetDeviceSelector())).ToArray();
                var phone=Select(phones);
                if(phone==null) status=phones.Length==0?"Pair a phone":"Choose phone in tray";
                else {
                    status="Connecting";
                    using(var connection=AudioPlaybackConnection.TryCreateFromId(phone.Id)) {
                        if(connection==null) throw new IOException("No endpoint");
                        await connection.StartAsync().AsTask().TimeoutAfter(15000);
                        var result=await connection.OpenAsync().AsTask().TimeoutAfter(20000);
                        if(result.Status!=AudioPlaybackConnectionOpenResultStatus.Success) throw new IOException(result.Status.ToString());
                        if(stop || revision!=rev) continue;
                        status="Connected - play on phone";
                        activePhone=phone;
                        Log("A2DP opened");
                        using(var session=CancellationTokenSource.CreateLinkedTokenSource(end.Token)) {
                            var media=Task.Run(()=>Media.Run(phone,session.Token));
                            try {
                                var rx=new Receiver();
                                var watch=new Watchdog();
                                var clock=Stopwatch.StartNew();
                                long checkAt=0;
                                rx.StopRequested=()=>{
                                    if(stop || revision!=rev)return true;
                                    if(clock.ElapsedMilliseconds<checkAt)return false;
                                    checkAt=clock.ElapsedMilliseconds+400;
                                    return connection.State==AudioPlaybackConnectionState.Closed;
                                };
                                long prev=0,report=0,prevSilent=0;
                                rx.Progress=(frames,max,silent)=>{
                                    if(watch.Check(frames,clock.ElapsedMilliseconds,Media.ReportsPlayback)){
                                        Log("Stalled capture while playing");
                                        throw new IOException("Stalled");
                                    }
                                    status=frames-prev<=silent-prevSilent?"Waiting for audio":"Live";
                                    prevSilent=silent;
                                    if(frames>prev) delay=1500;
                                    prev=frames;
                                    detail="Longest capture gap "+max+" ms";
                                    if(frames>=report){Task.Run(()=>Log("frames="+frames+" maxGapMs="+max+" silentFrames="+silent));report=frames+1440000;}
                                };
                                string reason=await Task.Factory.StartNew(()=>{
                                    uint index=0;
                                    IntPtr h=AvSetMmThreadCharacteristics("Audio",ref index);
                                    try {return rx.Run(phone.Id,true,false);}
                                    finally {if(h!=IntPtr.Zero) AvRevertMmThreadCharacteristics(h);}
                                },CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
                                Log("Capture stopped "+reason);
                            } finally {
                                session.Cancel();
                                await Task.WhenAny(media,Task.Delay(1000));
                            }
                        }
                    }
                }
            } catch(Exception e) {Log("A2DP "+e.GetType().Name+" "+e.HResult.ToString("X8"));}
            activePhone=null;
            if(!stop && revision==rev) {
                if(phones.Length>0 && Select(phones)!=null) status="Reconnecting";
                for(int t=0;t<delay && !stop && revision==rev;t+=250) await Task.Delay(250);
                delay=Math.Min(10000,delay*2);
            }
        }
    }
    [STAThread]
    static int Main(string[] args) {
        try {
            Directory.CreateDirectory(home);
            if(args.Length==2 && args[0]=="--test-reader")return Media.CheckReader(args[1]);
            if(args.Length==1 && args[0]=="--test"){Receiver.SelfTest();Media.Test();
                var w=new Watchdog();
                if(w.Check(0,0,false)||w.Check(0,50000,false)||w.Check(480,51000,true)||!w.Check(480,59000,true)||w.Check(960,59500,true))return 3;
                return 0;}
            int pid;
            if(args.Length!=1 || !int.TryParse(args[0],out pid))return 1;
            bool first;
            using(var single=new Mutex(true,@"Local\GTAVI.Bluetooth.Host.2",out first))
            using(var parent=Process.GetProcessById(pid))
            using(var shutdown=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\GTAVI.Bluetooth.Stop."+pid))
            using(var tray=new NotifyIcon())
            using(var menu=new ContextMenuStrip())
            using(var timer=new System.Windows.Forms.Timer()) {
                if(!first || parent.HasExited)return 0;
                if(File.Exists(Pref))choice=File.ReadAllText(Pref);
                tray.Icon=System.Drawing.SystemIcons.Information;
                tray.ContextMenuStrip=menu;
                tray.Visible=true;
                menu.Opening+=(s,e)=>{
                    menu.Items.Clear();
                    menu.Items.Add(status+" | "+Media.Label).Enabled=false;
                    menu.Items.Add(detail).Enabled=false;
                    foreach(var d in phones) {
                        var item=new ToolStripMenuItem(d.Name){Checked=choice==d.Id};
                        item.Click+=(a,b)=>{choice=d.Id;suspended=false;Interlocked.Increment(ref revision);try{File.WriteAllText(Pref,choice);}catch(Exception){Log("Cannot save selection");}};
                        menu.Items.Add(item);
                    }
                    if(activePhone!=null)Media.AddDeviceMenu(menu,activePhone);
                    if(!suspended)menu.Items.Add("Disconnect for another speaker",null,(a,b)=>{suspended=true;Interlocked.Increment(ref revision);});
                    menu.Items.Add("Reconnect",null,(a,b)=>{suspended=false;Interlocked.Increment(ref revision);});
                    menu.Items.Add("Open diagnostics",null,(a,b)=>Process.Start("explorer.exe",home));
                    e.Cancel=false;
                };
                Log("Starting");
                var discovery=Task.Run(RefreshPhones);
                var loop=Task.Run(Connect);
                var info=Task.Run(()=>Media.Publish(()=>status,end.Token));
                timer.Interval=300;
                timer.Tick+=(s,e)=>{
                    tray.Text="Bluetooth Radio | "+status+" | "+Media.Label;
                    if(parent.HasExited || shutdown.WaitOne(0))Application.ExitThread();
                };
                timer.Start(); Application.Run();
                stop=true; end.Cancel(); tray.Visible=false;
                try{Task.WaitAll(new[]{loop,info},4000);}catch(AggregateException ex){ex.Handle(x=>x is OperationCanceledException);}
                Log("Stopped");
            }
            return 0;
        } catch(Exception ex) {Log("Host "+ex.GetType().Name+" "+ex.HResult.ToString("X8"));return 2;}
    }
}
}
