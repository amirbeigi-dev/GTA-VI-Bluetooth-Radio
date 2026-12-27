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
    static string DeviceStatus(){
        var p=activePhone;
        return p==null?"Not connected":"Connected: "+p.Name;
    }
    static volatile DeviceInformation activePhone;
    internal static bool Live=>status=="Live";
    static async Task RefreshPhones() {
        while(!stop) {
            try {phones=(await DeviceInformation.FindAllAsync(AudioPlaybackConnection.GetDeviceSelector(),Media.IdentityProperties)).ToArray();}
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
    static async Task CapturePhone(DeviceInformation phone,AudioPlaybackConnection connection,int rev) {
        Func<bool> done=()=>stop || revision!=rev || connection.State!=AudioPlaybackConnectionState.Opened;
        int wait=1000;
        while(!done()){
            var rx=new Receiver{StopRequested=done};
            long prev=0,report=0,prevSilent=0;
            status="Connected - waiting for audio";
            rx.Progress=(frames,max,silent)=>{
                bool live=frames-prev>silent-prevSilent;
                status=live?"Live":"Waiting for audio";
                if(live)wait=1000;
                prevSilent=silent;prev=frames;
                detail="Longest capture gap "+max+" ms";
                if(frames>=report){
                    Task.Run(()=>Log("frames="+frames+" maxGapMs="+max+" silentFrames="+silent));
                    report=frames+1440000;
                }
            };
            try {
                var reason=await Task.Factory.StartNew(()=>{
                    uint index=0;
                    IntPtr h=AvSetMmThreadCharacteristics("Audio",ref index);
                    try {return rx.Run(phone.Id,true,false);}
                    finally {if(h!=IntPtr.Zero) AvRevertMmThreadCharacteristics(h);}
                },CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
                Log("Capture only: "+reason);
            } catch(OperationCanceledException) when(done()){return;}
              catch(Exception ex){Log("Capture only: "+rx.Stage+" "+ex.HResult.ToString("X8"));}
            status="Connected - waiting for audio";
            for(int t=0;t<wait && !done();t+=250)await Task.Delay(250);
            wait=Math.Min(8000,wait*2);
        }
    }
    // Register one sink per explicit selection. Never request an outbound
    // connection. Keep this instance alive across phone-initiated disconnects.
    static async Task Listen() {
        while(!stop){
            int rev=revision;
            var phone=Select(phones);
            if(phone==null){
                status=phones.Length==0?"Waiting for paired phone":"Select phone in tray";
                await Task.Delay(500);
                continue;
            }
            try {
                using(var sink=AudioPlaybackConnection.TryCreateFromId(phone.Id)){
                    if(sink==null)throw new IOException("No sink");
                    status="Enabling audio input";
                    await sink.StartAsync();
                    Log("Listening for incoming audio");
                    while(!stop && rev==revision){
                        status="Select PC on phone";
                        if(sink.State!=AudioPlaybackConnectionState.Opened){
                            await Task.Delay(250);
                            continue;
                        }
                        activePhone=phone;
                        Log("Incoming A2DP opened");
                        using(var session=CancellationTokenSource.CreateLinkedTokenSource(end.Token)){
                            var token=session.Token;
                            var media=Task.Run(()=>Media.Run(phone,token));
                            try {await CapturePhone(phone,sink,rev);}
                            finally {
                                activePhone=null;
                                session.Cancel();
                                await Task.WhenAny(media,Task.Delay(500));
                                detail="";
                                Log("Incoming A2DP ended");
                            }
                        }
                    }
                }
            } catch(Exception e){
                activePhone=null;
                status="Audio input unavailable";
                Log("Listener "+e.GetType().Name+" "+e.HResult.ToString("X8"));
                // Never loop back into StartAsync on failure.
                while(!stop && rev==revision)await Task.Delay(500);
            }
        }
    }
    [STAThread]
    static int Main(string[] args) {
        try {
            Directory.CreateDirectory(home);
            if(args.Length==2 && args[0]=="--test-reader")return Media.CheckReader(args[1]);
            if(args.Length==1 && args[0]=="--test"){Receiver.SelfTest();Media.Test();
                if(DeviceStatus()!="Not connected")return 3;
                return 0;}
            int pid;
            if(args.Length!=1 || !int.TryParse(args[0],out pid))return 1;
            Media.ParentPid=pid;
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
                Action refresh=null;
                menu.Opening+=(s,e)=>{
                    refresh=null;
                    menu.Items.Clear();
                    menu.Items.Add(status+" | "+Media.Summary).Enabled=false;
                    menu.Items.Add(DeviceStatus()).Enabled=false;
                    if(detail!="")menu.Items.Add(detail).Enabled=false;
                    foreach(var d in phones) {
                        var item=new ToolStripMenuItem(d.Name){Checked=choice==d.Id};
                        item.Click+=(a,b)=>{if(activePhone!=null && activePhone.Id==d.Id)return;choice=d.Id;Interlocked.Increment(ref revision);try{File.WriteAllText(Pref,choice);}catch(Exception){Log("Cannot save selection");}};
                        menu.Items.Add(item);
                    }
                    refresh=Media.AddRemoteMenu(menu);
                    var selected=activePhone;
                    if(selected!=null)refresh+=Media.AddDeviceMenu(menu,selected,()=>activePhone==selected);
                    menu.Items.Add("Open diagnostics",null,(a,b)=>Process.Start("explorer.exe",home));
                    e.Cancel=false;
                };
                // Create the message target before a background task can request BLE consent.
                Media.Tray=new WindowsFormsSynchronizationContext();
                Log("Starting");
                var discovery=Task.Run(RefreshPhones);
                var loop=Task.Run(Listen);
                var remote=Task.Run(()=>Media.RemoteLoop(end.Token));
                var info=Task.Run(()=>Media.Publish(DeviceStatus,end.Token));
                timer.Interval=300;
                timer.Tick+=(s,e)=>{
                    var caption="Bluetooth Radio | "+status+" | "+Media.Summary;
                    tray.Text=caption.Substring(0,Math.Min(63,caption.Length));
                    if(menu.Visible && menu.Items.Count>1){
                        menu.Items[0].Text=status+" | "+Media.Summary;
                        menu.Items[1].Text=DeviceStatus();
                        refresh?.Invoke();
                    }
                    if(parent.HasExited || shutdown.WaitOne(0))Application.ExitThread();
                };
                timer.Start(); Application.Run();
                stop=true; end.Cancel(); tray.Visible=false;
                try{Task.WaitAll(new[]{loop,info,remote},4000);}catch(AggregateException ex){ex.Handle(x=>x is OperationCanceledException);}
                Log("Stopped");
            }
            return 0;
        } catch(Exception ex) {Log("Host "+ex.GetType().Name+" "+ex.HResult.ToString("X8"));return 2;}
    }
}
}
