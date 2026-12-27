// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BTRadio {
sealed partial class Media {
    // The media remote belongs to the receiver, not to an audio session. iOS looks for
    // remote controls while it pairs, and pairing again drops the audio. The service has
    // to stay up through both, and in later sessions so that a paired iPhone can return.
    static volatile HandsetRemote remoteKeys;
    static volatile bool remoteWanted;
    static volatile string remoteError="";
    static string RemoteFile=>Path.Combine(Path.GetDirectoryName(BindingFile),"media-remote.txt");
    static bool RemoteReady {
        get{var r=remoteKeys;return remoteWanted && r!=null && r.Adopt();}
    }
    static string RemoteStatus(bool wanted,bool running,string error,int subscribers)=>
        !wanted?"Remote off":!running?(error==""?"Remote starting":"Remote: "+error):
        subscribers==0?"Remote on | Pair from iPhone Bluetooth settings":
        subscribers==1?"Remote on | Phone connected":"Remote on | Several phones connected";
    static string RemoteLabel {
        get{var r=remoteKeys;return RemoteStatus(remoteWanted,r!=null,remoteError,r==null?0:r.Subscribers().Length);}
    }
    // One phone at a time. Several subscribers are ambiguous, so none is controlled.
    static string SolePeer(string[] subscribers)=>subscribers.Length==1?subscribers[0]:null;

    static void WantRemote(bool on){
        remoteError="";
        remoteWanted=on;
        try{
            if(on)File.WriteAllText(RemoteFile,"on");
            else File.Delete(RemoteFile);
        }catch(Exception){Host.Log("Cannot save remote setting");}
        // End the current control session so the next one uses the right path.
        Request();
    }
    internal static async Task RemoteLoop(CancellationToken token){
        remoteWanted=File.Exists(RemoteFile);
        var clock=System.Diagnostics.Stopwatch.StartNew();
        long retry=0;
        try{
            while(!token.IsCancellationRequested){
                var active=remoteKeys;
                if(active!=null && (!remoteWanted || (active.Failed && clock.ElapsedMilliseconds>=retry))){
                    remoteKeys=null;
                    active.Dispose();
                    active=null;
                    Host.Log("Media remote stopped");
                }
                if(!remoteWanted)retry=0;
                else if(active==null && clock.ElapsedMilliseconds>=retry){
                    retry=clock.ElapsedMilliseconds+15000;
                    var next=new HandsetRemote();
                    try{
                        await next.Prepare(true);
                        next.Start();
                        remoteError="";
                        remoteKeys=next;
                        Host.Log("Media remote visible");
                    }catch(Exception e){
                        next.Dispose();
                        remoteError=e is NotSupportedException?"No BLE peripheral role":"unavailable";
                        Host.Log("Media remote "+e.HResult.ToString("X8")+" "+e.Message);
                    }
                }
                await Task.Delay(300,token);
            }
        }catch(OperationCanceledException){}
        finally{
            var last=remoteKeys;
            remoteKeys=null;
            last?.Dispose();
        }
    }
    internal static Action AddRemoteMenu(ContextMenuStrip menu){
        var label=menu.Items.Add(RemoteLabel);
        label.Enabled=false;
        var toggle=menu.Items.Add("",null,(s,e)=>WantRemote(!remoteWanted));
        Action refresh=()=>{
            label.Text=RemoteLabel;
            toggle.Text=remoteWanted?"Turn off iPhone remote":"Turn on iPhone remote";
            toggle.Enabled=!offering;
        };
        refresh();
        return refresh;
    }

    // A connected phone can leave a GATT query pending far longer than Windows documents.
    static async Task<T> Bounded<T>(Task<T> work,int limit,Func<bool> stop,Action<T> late,CancellationToken token){
        var clock=System.Diagnostics.Stopwatch.StartNew();
        try{
            while(!stop() && clock.ElapsedMilliseconds<limit)
                if(await Task.WhenAny(work,Task.Delay(Math.Min(250,limit),token))==work)return await work;
                else token.ThrowIfCancellationRequested();
        }finally{
            if(!work.IsCompleted){
                var ignored=work.ContinueWith(t=>{
                    if(t.Status==TaskStatus.RanToCompletion)late(t.Result);
                    else if(t.Exception!=null)Host.Log("Late query failed");
                },TaskScheduler.Default);
            }
        }
        throw new TimeoutException("No reply from phone");
    }
    static async Task TestRemoteService(){
        if(SolePeer(new string[0])!=null || SolePeer(new[]{"a"})!="a" || SolePeer(new[]{"a","b"})!=null)
            throw new Exception("Sole remote subscriber");
        if(RemoteStatus(false,true,"",1)!="Remote off" || RemoteStatus(true,false,"",0)!="Remote starting" ||
           !RemoteStatus(true,true,"",0).Contains("Pair") || !RemoteStatus(true,true,"",1).Contains("Phone connected"))
            throw new Exception("Remote status");
        if(await Bounded(Task.FromResult(4),1000,()=>false,v=>{},CancellationToken.None)!=4)throw new Exception("Bounded result");
        int late=0;
        var slow=new TaskCompletionSource<int>();
        try{
            await Bounded(slow.Task,40,()=>false,v=>Volatile.Write(ref late,v),CancellationToken.None);
            throw new Exception("Missing timeout");
        }catch(TimeoutException){}
        slow.SetResult(7);
        for(int i=0;i<100 && Volatile.Read(ref late)==0;i++)await Task.Delay(10);
        if(late!=7)throw new Exception("Late query result leaked");
    }
}
}
