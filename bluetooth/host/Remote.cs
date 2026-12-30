// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;

namespace BTRadio {
sealed partial class Media {
    static volatile string reason="Audio only";
    static volatile string detail="";
    static volatile int bindingRevision;
    static void State(string s) {
        if(reason==s)return;
        reason=s; Host.Log("Controls: "+s);
    }
    static volatile string selectedDuringSetup="";
    static void SelectDevice(DeviceInformation phone,string id) {
        try {
            lock(IdentityProperties)File.WriteAllLines(BindingFile,new[]{phone.Id,id});
            if(!offering)Request();
            else {selectedDuringSetup=id;detail="Selection saved for remote";}
        }catch(Exception){State("Cannot save selection");}
    }
    static volatile bool findIPhone;
    enum Mode { Standard, Invite, Stop }
    static volatile Mode requested;
    static volatile bool offering;
    static void Request(bool iphone=false,Mode mode=Mode.Standard){
        requested=mode;
        findIPhone=iphone;
        detail="";
        discovery="idle";game="waiting";
        State("Checking controls");
        Interlocked.Increment(ref bindingRevision);
    }
    static void DisposeServices(GattDeviceServicesResult result){
        if(result.Services!=null)foreach(var service in result.Services)service.Dispose();
    }
    static string Name(string s)=>s.Trim().Replace('\u2019','\'').Replace('\u2018','\'');
    static bool SameName(string a,string b)=>!String.IsNullOrWhiteSpace(a) &&
        String.Equals(Name(a),Name(b),StringComparison.OrdinalIgnoreCase);
    static string Saved(DeviceInformation phone) {
        if(!File.Exists(BindingFile))return "";
        string[] b;
        lock(IdentityProperties)b=File.ReadAllLines(BindingFile);
        return b.Length==2 && b[0]==phone.Id?b[1]:"";
    }
    internal static readonly string[] IdentityProperties={"System.Devices.ContainerId"};
    static Guid Container(DeviceInformation device){
        object value;
        return device.Properties.TryGetValue(IdentityProperties[0],out value) && value is Guid?(Guid)value:Guid.Empty;
    }
    static DeviceInformation[] Candidates(DeviceInformation[] list,DeviceInformation phone,string saved){
        if(saved!="")return list.Where(p=>Matches(saved,p.Id,true)).ToArray();
        var id=Container(phone);
        if(id!=Guid.Empty){
            var group=list.Where(p=>Container(p)==id).ToArray();
            if(group.Length!=0)return group;
        }
        return list.Where(p=>SameName(p.Name,phone.Name)).ToArray();
    }
    static volatile string linkStats="",discovery="idle",advert="off",game="waiting";
    static string Report(){
        var m=current;
        var summary=Summary;
        lock(m)return "BT Radio 0.8.0-alpha.1 | audio live="+Host.Live+" | "+summary+
            Environment.NewLine+"paired="+paired.Length+" "+linkStats+" | last advert="+advert+" keys="+m.keyReady+
            Environment.NewLine+"discovery="+discovery+" | "+RemoteLabel+" | capabilities="+m.Capabilities+
            " playing="+m.playing+" paused="+m.paused+" | "+game;
    }
    internal static Action AddDeviceMenu(ContextMenuStrip menu,DeviceInformation phone,Func<bool> active) {
        var controls=new ToolStripMenuItem("Phone controls");
        var header=controls.DropDownItems.Add("Status");
        var info=controls.DropDownItems.Add("Details");
        header.Enabled=info.Enabled=false;
        var invite=controls.DropDownItems.Add("Invite iPhone (AMS only)",null,(s,e)=>{if(active() && !offering)Request(false,Mode.Invite);});
        var stop=controls.DropDownItems.Add("Stop invitation",null,(s,e)=>{if(active() && offering)Request(false,Mode.Stop);});
        var iphone=controls.DropDownItems.Add("Find iPhone once",null,(s,e)=>{if(active() && !offering)Request(true);});
        var connect=controls.DropDownItems.Add("Connect controls once",null,(s,e)=>{if(active() && !offering)Request();});
        var copy=controls.DropDownItems.Add("Copy control report",null,(s,e)=>{
            try{Clipboard.SetText(Report());detail="Control report copied";}
            catch(Exception){detail="Clipboard unavailable";}
        });
        var choose=new ToolStripMenuItem("Select paired BLE phone");
        choose.DropDownOpening+=(sender,args)=>{
            choose.DropDownItems.Clear();
            var auto=Candidates(paired,phone,"");
            choose.DropDownItems.Add("Match automatically",null,(s,e)=>{if(active())SelectDevice(phone,"");});
            int i=0;
            foreach(var p in paired) {
                string tag=p.Id.Length>5?p.Id.Substring(p.Id.Length-5):(++i).ToString();
                choose.DropDownItems.Add((auto.Length==1 && auto[0].Id==p.Id?"[Audio match] ":"")+(String.IsNullOrWhiteSpace(p.Name)?"Unnamed":p.Name)+" ("+tag+")",null,
                    (s,e)=>{if(active())SelectDevice(phone,p.Id);});
            }
        };
        choose.DropDownItems.Add("Match automatically");
        controls.DropDownItems.Add(choose);
        controls.DropDownItems.Add("Windows Bluetooth settings",null,(s,e)=>{
            try{Process.Start(new ProcessStartInfo("ms-settings:bluetooth"){UseShellExecute=true});}catch(Exception){Host.Log("Settings unavailable");}
        });
        controls.DropDownItems.Add(new ToolStripSeparator());
        var buttons=new ToolStripItem[names.Length];
        for(int k=0;k<names.Length;k++){
            int ix=k;
            var item=controls.DropDownItems.Add(names[ix],null,(s,e)=>{
                if(!active())return;
                var m=current;
                lock(m)if((m.Capabilities&(1<<ix))==0)return;
                try{using(var ev=EventWaitHandle.OpenExisting(EventName(ix)))ev.Set();}
                catch(Exception){Host.Log("Controls not ready");}
            });
            buttons[ix]=item;
        }
        Action refresh=()=>{
            bool online=active();
            var m=current;
            int caps;
            lock(m){
                caps=online?m.Capabilities:0;
                header.Text=!online?"Audio disconnected":m.kind=="Audio only"?reason:
                    m.kind+" | "+(m.playing?"Playing":m.paused?"Paused":"State unknown");
            }
            copy.Text=offering && m.kind=="Audio only"?"Copy control report (in progress)":"Copy control report";
            info.Text=detail.Length>0?detail:"Audio and controls use separate Bluetooth links";
            bool busy=offering || reason=="Checking controls" || reason=="Scanning iPhone";
            invite.Visible=iphone.Visible=connect.Visible=!offering && !remoteWanted;
            stop.Visible=offering;
            invite.Enabled=connect.Enabled=online && !busy;
            iphone.Enabled=online && !busy && m.kind=="Audio only";
            choose.Enabled=online && (!offering || (discovery=="idle" && m.kind=="Audio only"));
            for(int i=0;i<buttons.Length;i++)buttons[i].Enabled=(caps&(1<<i))!=0;
        };
        menu.Items.Add(controls);
        refresh();
        return refresh;
    }
    internal static string Summary {
        get{
            var m=current;
            if(m.kind=="Audio only")return reason;
            if(m.keyReady)return m.kind;
            lock(m)return m.kind+(m.mask==0?" | No commands":(m.mask&96)==0?" | No seek":"");
        }
    }

    // Enumerate the Windows device list only. A late BLE connection is common
    // after audio starts. PhoneLink asks Windows to wait for the one matching phone.
    public static async Task Run(DeviceInformation phone,CancellationToken token) {
        int revision=bindingRevision;
        bool explicitRequest=false, dropped=false, missed=false;
        int misses=0;
        detail="";
        linkStats="";discovery="idle";advert="off";game="waiting";
        State("Audio only");
        using(var link=new PhoneLink())
        while(!token.IsCancellationRequested) {
            try{
                while(revision==bindingRevision) {
                    token.ThrowIfCancellationRequested();
                    if(remoteWanted){
                        // iOS attaches a remote only on a link that it opened itself.
                        // Do not connect to the phone from this side in the meantime.
                        link.Dispose();
                        explicitRequest=false;
                        var remote=remoteKeys;
                        if(RemoteReady && remote!=null){
                            detail="";
                            discovery="opening";
                            await ControlSession(remote,true,"remote",revision,token);
                        }else{
                            State("Waiting for iPhone remote");
                            detail=RemoteLabel;
                        }
                        await Task.Delay(500,token);
                        continue;
                    }
                    if(explicitRequest && requested!=Mode.Standard){
                        var mode=requested;
                        if(mode==Mode.Stop){link.Dispose();State("Remote off");break;}
                        discovery="idle";linkStats="";advert="starting";selectedDuringSetup="";offering=true;
                        try{
                            await Invite(phone,token,revision);
                        }catch(OperationCanceledException){throw;}
                         catch(Exception e){
                            State(e is NotSupportedException?"No BLE peripheral role":"Remote unavailable");
                            detail=e.Message;
                            Host.Log("Remote "+e.HResult.ToString("X8")+" "+detail);
                        }finally{offering=false;}
                        break;
                    }
                    var all=await DeviceInformation.FindAllAsync(BluetoothLEDevice.GetDeviceSelectorFromPairingState(true),IdentityProperties);
                    paired=all.ToArray();
                    string saved=Saved(phone);
                    var match=Candidates(paired,phone,saved);
                    var automatic=Candidates(paired,phone,"");
                    bool conflict=Conflict(saved,automatic.Length==1?automatic[0].Id:"","");
                    linkStats="matches="+match.Length+" saved="+(saved!="")+" automatic="+automatic.Length+" conflict="+conflict+" link="+(link.Held?"held":"none");
                    if(!explicitRequest && conflict){
                        State("Saved phone differs");
                        detail="Check Select paired BLE phone";
                        break;
                    }
                    token.ThrowIfCancellationRequested();
                    if(revision!=bindingRevision)break;
                    if(match.Length==1){
                        var pick=match[0];
                        await link.Hold(pick.Id,revision,token);
                        var connected=await DeviceInformation.FindAllAsync(BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected));
                        bool linked=connected.Any(p=>p.Id==pick.Id);
                        bool appleOnly=explicitRequest && findIPhone;
                        if(explicitRequest || linked){
                            token.ThrowIfCancellationRequested();
                            if(revision!=bindingRevision)break;
                            Windows.Devices.Bluetooth.Advertisement.BluetoothLEAdvertisementReceivedEventArgs signal=null;
                            if(appleOnly && !linked){
                                State("Scanning iPhone");
                                signal=await FindPhone(pick.Id,revision,token);
                                Host.Log(signal==null?"No matching advertisement, using paired ID":"Matched a live paired iPhone");
                            }
                            token.ThrowIfCancellationRequested();
                            if(revision!=bindingRevision)break;
                            using(var device=await OpenOnTray(pick.Id,signal,revision,token)){
                                token.ThrowIfCancellationRequested();
                                if(revision!=bindingRevision)break;
                                if(device==null){State("BLE access denied");break;}
                                if(explicitRequest || device.ConnectionStatus==BluetoothConnectionStatus.Connected){
                                    State("Checking controls");
                                    // Exactly one discovery per session or deliberate selection.
                                    // Query only AMS on the manual iPhone path. No second request on failure.
                                    bool live=linked || signal!=null || device.ConnectionStatus==BluetoothConnectionStatus.Connected;
                                    var query=appleOnly?
                                        device.GetGattServicesForUuidAsync(ams,BluetoothCacheMode.Uncached).AsTask():
                                        device.GetGattServicesAsync(BluetoothCacheMode.Uncached).AsTask();
                                    int asked=revision;
                                    var result=await Bounded(query,20000,()=>asked!=bindingRevision,DisposeServices,token);
                                    try{
                                        token.ThrowIfCancellationRequested();
                                        if(revision!=bindingRevision)break;
                                        discovery=result.Status.ToString();
                                        if(result.Status!=GattCommunicationStatus.Success){
                                            missed=true;
                                            State(DiscoveryStatus(appleOnly,live,result.Status));
                                            detail="Service discovery: "+result.Status;
                                            Host.Log(detail);
                                            break;
                                        }
                                        var service=new[]{ams,Id(0x1849),Id(0x1848)}.Select(id=>result.Services.FirstOrDefault(x=>x.Uuid==id)).FirstOrDefault(x=>x!=null);
                                        if(service==null){missed=true;State(appleOnly?"No Apple service":"No AMS or MCS");break;}
                                        if(!appleOnly && device.ConnectionStatus!=BluetoothConnectionStatus.Connected){dropped=true;State("BLE offline");break;}
                                        detail="";
                                        try{
                                            await new Media().Service(service,device,token,revision,appleOnly);
                                        }catch(OperationCanceledException){throw;}
                                         catch(Exception ex) when(appleOnly){
                                            State("AMS link failed");
                                            detail="AMS: "+ex.Message;
                                            Host.Log(detail);
                                            break;
                                        }
                                        if(!token.IsCancellationRequested && revision==bindingRevision){dropped=true;State("Controls offline");}
                                        break;
                                    }finally{DisposeServices(result);}
                                }
                            }
                        }
                        State(link.Held?"Waiting for phone link":"BLE offline");
                        if(link.Held)detail="Unlock the phone, or turn on iPhone remote";
                    }else State(paired.Length==0?"No paired BLE":"Select BLE phone");
                    explicitRequest=false;
                    await Task.Delay(2500,token);
                }
            }catch(OperationCanceledException){return;}
             catch(TimeoutException e){missed=true;discovery="timeout";Host.Log(e.Message);State(e.Message);}
             catch(Exception e){missed=true;Host.Log("Control discovery "+e.GetType().Name+" "+e.HResult.ToString("X8"));State("BLE unavailable");}
            bool again=revision==bindingRevision && (remoteWanted ||
                (dropped || missed) && Resume(link.Held,dropped,explicitRequest,ref misses));
            dropped=missed=false;
            if(again){
                explicitRequest=false;
                for(int t=0;t<3000 && revision==bindingRevision;t+=250){
                    try{await Task.Delay(250,token);}catch(OperationCanceledException){return;}
                }
                if(revision==bindingRevision)continue;
            }
            // Otherwise only a manual click can open it again.
            while(revision==bindingRevision)await Task.Delay(250,token);
            revision=bindingRevision;
            explicitRequest=true;
            misses=0;
        }
    }
}
}
