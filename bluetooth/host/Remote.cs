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
    static void SelectDevice(DeviceInformation phone,string id) {
        try {
            File.WriteAllLines(BindingFile,new[]{phone.Id,id});
            Request();
        }catch(Exception){State("Cannot save selection");}
    }
    static volatile bool findIPhone;
    enum Mode { Standard, Keys, Invite, Stop }
    static volatile Mode requested;
    static volatile bool offering;
    static void Request(bool iphone=false,Mode mode=Mode.Standard){
        requested=mode;
        findIPhone=iphone;
        detail="";
        State("Checking controls");
        Interlocked.Increment(ref bindingRevision);
    }
    static string Name(string s)=>s.Trim().Replace('\u2019','\'').Replace('\u2018','\'');
    static bool SameName(string a,string b)=>!String.IsNullOrWhiteSpace(a) &&
        String.Equals(Name(a),Name(b),StringComparison.OrdinalIgnoreCase);
    static string Saved(DeviceInformation phone) {
        if(!File.Exists(BindingFile))return "";
        var b=File.ReadAllLines(BindingFile);
        return b.Length==2 && b[0]==phone.Id?b[1]:"";
    }
    internal static void AddDeviceMenu(ContextMenuStrip menu,DeviceInformation phone) {
        var controls=new ToolStripMenuItem("Phone controls");
        var m=current;
        int caps;
        lock(m)caps=m.Capabilities;
        controls.DropDownItems.Add(m.kind=="Audio only"?reason:m.kind+" | "+(m.playing?"Playing":m.paused?"Paused":"State unknown")).Enabled=false;
        if(detail!="")controls.DropDownItems.Add(detail).Enabled=false;
        if(offering){
            controls.DropDownItems.Add("Stop media remote",null,(s,e)=>Request(false,Mode.Stop));
        }else{
            controls.DropDownItems.Add("Start media remote",null,(s,e)=>Request(false,Mode.Keys));
            controls.DropDownItems.Add("Invite iPhone (AMS only)",null,(s,e)=>Request(false,Mode.Invite));
        }
        var iphone=controls.DropDownItems.Add("Find iPhone once",null,(s,e)=>Request(true));
        iphone.Enabled=m.kind=="Audio only" && reason!="Scanning iPhone" && reason!="Checking controls";
        controls.DropDownItems.Add("Connect controls once",null,(s,e)=>Request());
        var choose=new ToolStripMenuItem("Select paired BLE phone");
        choose.DropDownItems.Add("Match by phone name",null,(s,e)=>SelectDevice(phone,""));
        int i=0;
        foreach(var p in paired) {
            string tag=p.Id.Length>5?p.Id.Substring(p.Id.Length-5):(++i).ToString();
            choose.DropDownItems.Add(p.Name+" ("+tag+")",null,(s,e)=>SelectDevice(phone,p.Id));
        }
        controls.DropDownItems.Add(choose);
        controls.DropDownItems.Add("Windows Bluetooth settings",null,(s,e)=>{
            try{Process.Start(new ProcessStartInfo("ms-settings:bluetooth"){UseShellExecute=true});}catch(Exception){Host.Log("Settings unavailable");}
        });
        controls.DropDownItems.Add(new ToolStripSeparator());
        for(int k=0;k<names.Length;k++){
            int ix=k;
            var item=controls.DropDownItems.Add(names[ix],null,(s,e)=>{
                if(current!=m)return;
                try{using(var ev=EventWaitHandle.OpenExisting(EventName(ix)))ev.Set();}
                catch(Exception){Host.Log("Controls not ready");}
            });
            item.Enabled=(caps&(1<<ix))!=0;
        }
        menu.Items.Add(controls);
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
    // after audio starts. No GATT access before Connected unless the user clicks.
    public static async Task Run(DeviceInformation phone,CancellationToken token) {
        int revision=bindingRevision;
        bool explicitRequest=false;
        detail="";
        State("Audio only");
        while(!token.IsCancellationRequested) {
            try{
                while(revision==bindingRevision) {
                    token.ThrowIfCancellationRequested();
                    if(explicitRequest && requested!=Mode.Standard){
                        var mode=requested;
                        if(mode==Mode.Stop){State("Remote off");break;}
                        offering=true;
                        try{
                            await Invite(phone,token,revision,mode==Mode.Keys);
                        }catch(OperationCanceledException){throw;}
                         catch(Exception e){
                            State(e is NotSupportedException?"No BLE peripheral role":"Remote unavailable");
                            detail=e.Message;
                            Host.Log("Remote "+e.HResult.ToString("X8")+" "+detail);
                        }finally{offering=false;}
                        break;
                    }
                    var all=await DeviceInformation.FindAllAsync(BluetoothLEDevice.GetDeviceSelectorFromPairingState(true));
                    paired=all.Where(p=>!String.IsNullOrWhiteSpace(p.Name)).ToArray();
                    string saved=Saved(phone);
                    var match=all.Where(p=>saved==""?SameName(p.Name,phone.Name):p.Id==saved).ToArray();
                    token.ThrowIfCancellationRequested();
                    if(revision!=bindingRevision)break;
                    if(match.Length==1){
                        var pick=match[0];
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
                                    var result=appleOnly?
                                        await device.GetGattServicesForUuidAsync(ams,BluetoothCacheMode.Cached):
                                        await device.GetGattServicesAsync(BluetoothCacheMode.Uncached);
                                    try{
                                        token.ThrowIfCancellationRequested();
                                        if(revision!=bindingRevision)break;
                                        if(result.Status!=GattCommunicationStatus.Success){
                                            State(DiscoveryStatus(appleOnly,live,result.Status));
                                            detail="Service discovery: "+result.Status;
                                            Host.Log(detail);
                                            break;
                                        }
                                        var service=new[]{ams,Id(0x1849),Id(0x1848)}.Select(id=>result.Services.FirstOrDefault(x=>x.Uuid==id)).FirstOrDefault(x=>x!=null);
                                        if(service==null){State(appleOnly?"No Apple service":"No AMS or MCS");break;}
                                        if(!appleOnly && device.ConnectionStatus!=BluetoothConnectionStatus.Connected){State("BLE offline");break;}
                                        try{
                                            await new Media().Service(service,device,token,revision,appleOnly);
                                        }catch(OperationCanceledException){throw;}
                                         catch(Exception ex) when(appleOnly){
                                            State("AMS link failed");
                                            detail="AMS: "+ex.Message;
                                            Host.Log(detail);
                                            break;
                                        }
                                        if(!token.IsCancellationRequested && revision==bindingRevision)State("Controls offline");
                                        break;
                                    }finally{if(result.Services!=null)foreach(var service in result.Services)service.Dispose();}
                                }
                            }
                        }
                        State("BLE offline");
                    }else State(paired.Length==0?"No paired BLE":"Select BLE phone");
                    explicitRequest=false;
                    await Task.Delay(2500,token);
                }
            }catch(OperationCanceledException){return;}
             catch(Exception e){Host.Log("Control discovery "+e.GetType().Name+" "+e.HResult.ToString("X8"));State("BLE unavailable");}
            // On service error or link loss only a manual click can open it again.
            while(revision==bindingRevision)await Task.Delay(250,token);
            revision=bindingRevision;
            explicitRequest=true;
        }
    }
}
}
