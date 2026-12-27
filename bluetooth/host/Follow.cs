// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Threading;
using System.Diagnostics;

namespace BTRadio {
// One instance per connected media service. Never carry a pending Play across devices.
sealed class Follow {
    internal const int None=-1, Play=0, Pause=1;
    enum Phase { Idle, Listening, Leaving, Waiting, Owned }
    Phase phase;
    long since;
    int track;
    internal void Cancel(){phase=Phase.Idle;}
    internal int Step(long now,bool enabled,bool audible,bool playing,bool paused,int mask,int song) {
        if(!enabled){Cancel();return None;}
        if(phase==Phase.Waiting || phase==Phase.Owned) {
            if(track!=song){Cancel();return None;}
            if(phase==Phase.Waiting){
                if(now-since>3000){Cancel();return None;}
                if(!paused)return None;
                phase=Phase.Owned;
            }
            if(!paused){Cancel();return None;}
            if(audible) {
                // Some players advertise Play shortly after confirming Pause.
                if((mask&1)!=0){Cancel();return Play;}
                if(phase==Phase.Owned && now-since>=3000)Cancel();
            }
            return None;
        }
        if(audible) {
            phase=playing?Phase.Listening:Phase.Idle;
            track=song;
        } else if(!playing || song!=track)Cancel();
        else if(phase==Phase.Listening){phase=Phase.Leaving;since=now;}
        else if(phase==Phase.Leaving && now-since>=240){
            if((mask&2)==0){Cancel();return None;}
            phase=Phase.Waiting;since=now;
            return Pause;
        }
        return None;
    }

    // Without playback feedback, use the dedicated Pause usage on exit only.
    // A successful HID write does not mean that a player actually paused.
    internal int StepKeys(long now,bool enabled,bool audible,bool streaming){
        int action=Step(now,enabled,audible,streaming,false,2,0);
        if(action!=Pause)return None;
        Cancel();
        return Pause;
    }
    internal static void Test(){
        var h=new Follow();
        if(h.StepKeys(0,true,false,true)!=None || h.StepKeys(10,true,true,true)!=None ||
           h.StepKeys(100,true,false,true)!=None || h.StepKeys(350,true,false,true)!=Pause ||
           h.StepKeys(700,true,false,true)!=None || h.StepKeys(900,true,true,true)!=None ||
           h.StepKeys(1000,false,false,true)!=None || h.StepKeys(1600,true,false,true)!=None ||
           h.StepKeys(1700,true,true,false)!=None || h.StepKeys(2100,true,false,false)!=None)
            throw new Exception("HID exit pause once, no blind resume");
        var f=new Follow();
        Action<long,bool,bool,int> check=(time,car,playing,want)=>{
            if(f.Step(time,true,car,playing,!playing,3,1)!=want)throw new Exception("Transport at "+time);
        };
        check(0,false,true,None); // opening a game must leave other playback alone
        check(10,true,true,None);check(20,false,true,None);check(180,true,true,None);
        check(200,false,true,None);check(450,false,true,Pause);check(550,false,true,None);
        check(600,false,false,None);check(800,true,false,Play);check(900,true,false,None);
        check(1000,true,true,None);check(1100,true,false,None);check(1600,false,false,None);
        check(2000,true,false,None); // pre-existing manual pause
        check(2100,true,true,None);check(2200,false,true,None);check(2500,false,true,Pause);
        check(2600,true,true,None);check(2700,true,false,Play); // delayed ack
        check(3000,true,true,None);check(3100,false,true,None);check(3400,false,true,Pause);
        if(f.Step(3600,true,true,false,true,3,2)!=None)throw new Exception("Song changed");
        check(4000,true,true,None);check(4100,false,true,None);check(4400,false,true,Pause);
        check(8000,true,false,None); // timeout
        check(8100,true,true,None);check(8200,false,true,None);check(8500,false,true,Pause);
        if(f.Step(8600,false,true,false,true,3,1)!=None)throw new Exception("Disabled");
        check(9000,true,false,None);
        check(9100,true,true,None);check(9200,false,true,None);
        if(f.Step(9500,true,false,true,false,0,1)!=None)throw new Exception("Audio only");
    }
}

sealed class GameSignals : IDisposable {
    EventWaitHandle enabled,audible,beat;
    readonly Stopwatch clock=Stopwatch.StartNew();
    long last=-2000;
    internal GameSignals(int pid){
        try{
            enabled=EventWaitHandle.OpenExisting(@"Local\GTAVI.Bluetooth.Follow."+pid);
            audible=EventWaitHandle.OpenExisting(@"Local\GTAVI.Bluetooth.Audible."+pid);
            beat=EventWaitHandle.OpenExisting(@"Local\GTAVI.Bluetooth.Beat."+pid);
        }catch(WaitHandleCannotBeOpenedException){}catch(UnauthorizedAccessException){}
    }
    internal string Status="game signals missing";
    internal int Poll(Follow f,bool playing,bool paused,int mask,int song,bool pauseOnly){
        if(beat==null)return Follow.None;
        long now=clock.ElapsedMilliseconds;
        if(beat.WaitOne(0))last=now;
        // Menus can suspend script ticks entirely.
        bool on=enabled.WaitOne(0),listening=now-last<1500 && audible.WaitOne(0);
        Status=!on?"auto pause off":listening?"radio audible":"radio inactive";
        return pauseOnly?f.StepKeys(now,on,listening,Host.Live):f.Step(now,on,listening,playing,paused,mask,song);
    }
    public void Dispose(){beat?.Dispose();audible?.Dispose();enabled?.Dispose();}
}
}
