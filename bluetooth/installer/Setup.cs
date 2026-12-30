// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Net;
using static System.IO.Path;

static partial class Setup {
    const string title="Bluetooth Radio", version="0.8.0-alpha.1", marker="keys-080";
    const string viseURL="https://github.com/letilav0/VISE/releases/download/v0.9.10/VISE-Runner-Bundle-0.9.10-windows-x64.zip";
    const string viseHash="41347f3544e188437c1a8f82ca8f8cfaa033301bb4f0f22086ae75ad530d2468";
    // WingVIn runs VISE plugins through ReVISE, from ReVISE's data folder. VODKA has VISE beside vodka.exe.
    const string reviseURL="https://github.com/j5bak928-a11y/ReVise/releases/latest", wingData=@"mods\.pengvin\data\vise";
    static bool wing;
    static string Folder=>wing?"user-plugins":"plugins";
    static string plugin=>Folder+@"\Bluetooth-Radio.asi";
    static string old=>Folder+@"\gta6-custom-radio.asi";
    static string data=>Folder+@"\gta6-custom-radio";
    static readonly string[] loader={@"profiles\1.0.2.1.json",@"profiles\natives.1.0.2.1.json","vise_core.dll","xinput1_4.dll","vise.ini"};
    static string[] variants=>new[]{plugin,old}.SelectMany(f=>new[]{f,f+".off",Combine(Folder,"disabled",GetFileName(f)),Combine(Folder,".disabled",GetFileName(f))}).ToArray();
    // Short names: .NET Framework stops at 260 characters, and WingVIn's data folder is deep already.
    static string Id()=>Guid.NewGuid().ToString("N").Substring(0,8);
    static string root;
    static string State=>Safe(@".bt-radio\bluetooth-v2");
    static string Safe(string rel) {
        if(string.IsNullOrWhiteSpace(rel)||rel.Contains(":")||IsPathRooted(rel)||rel.Split('\\','/').Any(x=>x==".." || x=="."))
            throw new IOException("Invalid path");
        string path=GetFullPath(Combine(root,rel));
        if(!path.StartsWith(root.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("Outside runner folder");
        for(string p=path;p!=null;p=GetDirectoryName(p)) {
            try {if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked path "+p);}
            catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
        }
        return path;
    }
    static void Closed() {
        foreach(var name in new[]{"vodka","vodka-launcher","WingVIn","game_scarlett_master","BluetoothRadio"})
            if(Process.GetProcessesByName(name).Length>0)throw new IOException("Close the game, the receiver and the launcher (VODKA or WingVIn), including its tray icon.");
    }
    static string Hash(string path){
        using(var h=SHA256.Create())using(var f=File.OpenRead(path))
            return BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant();
    }
    static void Move(string a,string b){Directory.CreateDirectory(GetDirectoryName(b));File.Move(a,b);}
    static bool Exists(string rel)=>File.Exists(Safe(rel));
    static bool NeedsVise(){
        if(wing){
            if(!File.Exists(GetFullPath(Combine(root,@"..\..\..\vise\vise.dll"))))throw new IOException("WingVIn needs ReVISE to run this mod. Install ReVISE first, then run this setup again.\n\n"+reviseURL);
            return false;
        }
        if(Exists("xinput1_4.dll.off"))throw new IOException("Enable VISE in VODKA first.");
        if(loader.Take(4).All(Exists))return false;
        if(loader.Concat(new[]{"ViceHook.dll","xinput1_4_orig.dll","vise-bundle.json","vise.log",@"mods\ViceHook.dll"}).Any(Exists)
           || (Directory.Exists(Safe("plugins")) && Directory.GetFiles(Safe("plugins"),"*.asi").Length!=0))
            throw new IOException("Incomplete VISE or another loader detected. Repair VISE before setup.");
        return true;
    }
    static void FetchVise(string stage) {
        string path=Combine(stage,"VISE.zip");
        using(var web=new WebClient()){web.Headers["User-Agent"]="BluetoothRadio-Setup";web.DownloadFile(viseURL,path);}
        if(Hash(path)!=viseHash)throw new IOException("VISE SHA-256 mismatch");
        using(var archive=ZipFile.OpenRead(path)){
            var file=archive.Entries.Single(e=>e.Name=="vise_core.dll");
            string prefix=file.FullName.Substring(0,file.FullName.Length-file.Name.Length);
            foreach(string rel in loader){
                string target=Combine(stage,rel);
                Directory.CreateDirectory(GetDirectoryName(target));
                archive.Entries.Single(e=>e.FullName.Replace('/','\\')==prefix.Replace('/','\\')+rel).ExtractToFile(target);
            }
        }
        File.Delete(path);
    }
    static string[] Unpack(string stage){
        using(var data=Assembly.GetExecutingAssembly().GetManifestResourceStream("Payload.zip"))
        using(var archive=new ZipArchive(data,ZipArchiveMode.Read))archive.ExtractToDirectory(stage);
        if(wing)Directory.Move(Combine(stage,"plugins"),Combine(stage,Folder));
        if(!File.Exists(Combine(stage,plugin))||!File.Exists(Combine(stage,syncHost)))throw new IOException("Incomplete payload");
        return Directory.GetFiles(stage,"*",SearchOption.AllDirectories).Select(p=>p.Substring(stage.Length+1)).ToArray();
    }
    static void Apply(bool add,bool simulateFailure=false){
        Closed();
        if(add!=NeedsVise() || Directory.Exists(State))throw new IOException("Install state changed");
        if(variants.Count(Exists)>1 || Exists(@"mods\gta6-custom-radio.asi")||Exists(@"mods\Bluetooth-Radio.asi"))throw new IOException("Duplicate radio plugins detected");
        var work=Safe(@".bt-radio\stage-"+Id());
        var stage=Combine(work,"new");
        Directory.CreateDirectory(stage);
        var installed=new List<string>();var moved=new List<string>();
        try {
            var files=Unpack(stage).Where(f=>!Exists(f)||variants.Contains(f)||f.EndsWith(@"\BluetoothRadio.exe")||f.Contains(@"\stations\Bluetooth\")).ToList();
            if(add){FetchVise(stage);files.AddRange(loader);}
            var before=files.Concat(variants).Distinct().Where(Exists).ToArray();
            foreach(string f in before){
                var copy=Combine(work,"backup",f);
                Directory.CreateDirectory(GetDirectoryName(copy));File.Copy(Safe(f),copy);
                if(Hash(copy)!=Hash(Safe(f)))throw new IOException("Backup failed "+f);
            }
            var checks=files.ToDictionary(f=>f,f=>Hash(Combine(stage,f)));
            File.WriteAllLines(Combine(work,"manifest"),checks.Select(k=>k.Value+" "+k.Key));
            File.WriteAllLines(Combine(work,"originals"),before.Select(f=>Hash(Safe(f))+" "+f));
            Closed();
            foreach(string f in before) {
                if(Hash(Safe(f))!=Hash(Combine(work,"backup",f)))throw new IOException("Changed during backup");
                Move(Safe(f),Combine(work,"original",f));moved.Add(f);
            }
            foreach(string f in files.OrderBy(f=>f==plugin)){
                Move(Combine(stage,f),Safe(f));installed.Add(f);
                if(simulateFailure || Hash(Safe(f))!=checks[f])throw new IOException("Install verification failed "+f);
            }
            File.WriteAllText(Combine(work,marker),version);
            Directory.Move(work,State);
        }catch{
            foreach(var f in installed) Move(Safe(f),Combine(work,"failed",f));
            foreach(var f in moved) Move(Combine(work,"original",f),Safe(f));
            throw;
        }
    }
    static Dictionary<string,string> Manifest(string name) {
        var table=File.ReadAllLines(Safe(@".bt-radio\bluetooth-v2\"+name)).ToDictionary(x=>x.Substring(65),x=>x.Substring(0,64));
        foreach(var f in table.Keys) {
            if(!variants.Contains(f) && !loader.Contains(f) && !f.StartsWith(data+"\\",StringComparison.OrdinalIgnoreCase))
                throw new IOException("Unexpected receipt path");
            Safe(f);
        }
        return table;
    }
    static void Undo(){
        Closed();
        var before=Manifest("originals");var installed=Manifest("manifest");
        string active=variants.SingleOrDefault(Exists);
        if(active==null||!installed.ContainsKey(plugin)||Hash(Safe(active))!=installed[plugin])throw new IOException("Radio moved or changed. Keep the backup in "+State);
        if(active!=plugin){installed[active]=installed[plugin];installed.Remove(plugin);}
        foreach(var pair in before){
            string path=Safe(@".bt-radio\bluetooth-v2\original\"+pair.Key);
            if(Hash(path)!=pair.Value || (Exists(pair.Key)&&!installed.ContainsKey(pair.Key)))throw new IOException("Restore conflict "+pair.Key);
        }
        // Keep shared VISE if other plugins were added. Preserve locally edited data.
        bool shared=Directory.GetFiles(Safe(Folder),"*.asi").Any(p=>!variants.Contains(p.Substring(root.Length+1),StringComparer.OrdinalIgnoreCase))
            || Directory.Exists(Safe("scripts")) && Directory.GetFileSystemEntries(Safe("scripts")).Length>0
            || loader.Any(f=>installed.ContainsKey(f) && (!Exists(f)||Hash(Safe(f))!=installed[f]));
        var moved=new List<string>();var restored=new List<string>();
        var outDir=Combine(State,"removed-"+Id());
        try {
            foreach(var pair in installed) {
                var f=pair.Key;
                if(!Exists(f) || (shared && loader.Contains(f)))continue;
                if(!before.ContainsKey(f) && Hash(Safe(f))!=pair.Value)continue;
                Move(Safe(f),Combine(outDir,f));moved.Add(f);
            }
            foreach(var f in before.Keys){Move(Combine(State,"original",f),Safe(f));restored.Add(f);}
            Directory.Move(State,State+"-restored-"+Id());
        } catch{
            foreach(var f in restored)Move(Safe(f),Combine(State,"original",f));
            foreach(var f in moved)Move(Combine(outDir,f),Safe(f));
            throw;
        }
    }
    const string syncDir=@".bt-radio\"+marker;
    static string syncHost=>data+@"\BluetoothRadio.exe";
    static void UpdateSync(bool undo){
        Closed();
        var targets=new[]{Safe(syncHost),Safe(plugin)};
        if(!Exists(plugin)||!Exists(syncHost)||variants.Count(Exists)!=1)throw new IOException("Enable the installed Bluetooth-Radio.asi first, then close the launcher.");
        var dir=Safe(syncDir);
        var temp=Safe(@".bt-radio\stage-"+Id());
        Directory.CreateDirectory(temp);
        var check=new string[4];
        var recorded=undo?File.ReadAllLines(Safe(syncDir+@"\receipt")):null;
        var stage=Combine(temp,"payload");
        if(!undo)Unpack(stage);
        for(int i=0;i<2;i++){
            var next=Combine(temp,i+".new");
            if(undo)File.Copy(Safe(syncDir+"\\"+i+".old"),next);
            else File.Copy(Combine(stage,i==0?syncHost:plugin),next);
            check[i]=Hash(targets[i]);check[i+2]=Hash(next);
            if(undo && (recorded.Length!=4||recorded[i]!=check[i+2]||recorded[i+2]!=check[i]))
                throw new IOException("Files changed since update. Backup preserved in "+dir);
        }
        File.WriteAllLines(Combine(temp,"receipt"),check);
        Closed();
        int done=0;
        try{
            for(int i=0;i<2;i++){
                string prior=Combine(temp,i+".old");
                File.Replace(Combine(temp,i+".new"),targets[i],prior);
                ++done;
                if(Hash(prior)!=check[i] || Hash(targets[i])!=check[i+2])throw new IOException("Verification failed");
            }
            if(undo)Directory.Move(dir,dir+"-restored-"+Id());
            else Directory.Move(temp,dir);
        }catch{
            while(done>0){--done;File.Replace(Combine(temp,done+".old"),targets[done],null);}
            throw;
        }
    }
    static void Test(){Test(false);Test(true);}
    static void Test(bool wingvin){
        wing=wingvin;
        string home=Combine(GetTempPath(),"Radio Fixture "+Id());
        root=wing?Combine(home,wingData):home;
        Directory.CreateDirectory(home);
        try{
            if(wing){
                bool refused=false;
                try{NeedsVise();}catch(IOException){refused=true;}
                if(!refused || Directory.Exists(root))throw new Exception("Missing ReVISE");
                Directory.CreateDirectory(Combine(home,@"mods\vise"));
                File.WriteAllText(Combine(home,@"mods\vise\vise.dll"),"ReVISE");
            }else if(!NeedsVise())throw new Exception("Empty");
            foreach(var f in loader) {
                Directory.CreateDirectory(GetDirectoryName(Safe(f)));
                File.WriteAllText(Safe(f),"VISE");
            }
            Apply(false);
            if(!Exists(plugin) || !Exists(syncHost) || !Exists(data+@"\radio.ini"))throw new Exception("Clean setup");
            Undo();
            if(Exists(plugin) || Exists(syncHost) || NeedsVise())throw new Exception("Clean rollback");
            foreach(var f in loader.Concat(new[]{old,data+@"\radio.ini",@".bt-radio\active.json"})){
                Directory.CreateDirectory(GetDirectoryName(Safe(f)));File.WriteAllText(Safe(f),"old");
            }
            if(NeedsVise())throw new Exception("VISE");
            try{Apply(false,true);throw new Exception("Fault");}catch(IOException){}
            if(!Exists(old)||Exists(plugin))throw new Exception("Rollback");
            Apply(false);
            if(!Exists(plugin)||Exists(old)||File.ReadAllText(Safe(data+@"\radio.ini"))!="old")throw new Exception("Upgrade");
            if(!Exists(@".bt-radio\bluetooth-v2\"+marker))throw new Exception("Missing version");
            var asi=File.ReadAllBytes(Safe(plugin));
            var host=File.ReadAllBytes(Safe(syncHost));
            File.WriteAllText(Safe(plugin),"prior ASI");
            File.WriteAllText(Safe(syncHost),"prior host");
            UpdateSync(false);
            if(!asi.SequenceEqual(File.ReadAllBytes(Safe(plugin))) || !host.SequenceEqual(File.ReadAllBytes(Safe(syncHost))))throw new Exception("Patch");
            UpdateSync(true);
            if(File.ReadAllText(Safe(plugin))!="prior ASI" || File.ReadAllText(Safe(syncHost))!="prior host")throw new Exception("Patch undo");
            File.WriteAllBytes(Safe(plugin),asi);
            File.WriteAllBytes(Safe(syncHost),host);
            Move(Safe(plugin),Safe(plugin+".off"));Undo();
            if(Exists(plugin+".off")||File.ReadAllText(Safe(old))!="old"||File.ReadAllText(Safe(@".bt-radio\active.json"))!="old")throw new Exception("Undo");
        if(wing && Directory.Exists(Combine(root,"plugins")))throw new Exception("Wrong WingVIn folder");
        }finally{Directory.Delete(home,true);}
    }
    [STAThread] static int Main(string[] args){
        bool test=args.Length==1 && args[0]=="--test";
        try{
            if(test){Test();return 0;}
            Application.EnableVisualStyles();
            using(var picker=new OpenFileDialog{Title="Select WingVIn.exe or vodka.exe",Filter="WingVIn or VODKA|WingVIn.exe;vodka.exe"}){
                if(picker.ShowDialog()!=DialogResult.OK)return 0;
                wing=GetFileName(picker.FileName).Equals("WingVIn.exe",StringComparison.OrdinalIgnoreCase);
                if(!wing && !GetFileName(picker.FileName).Equals("vodka.exe",StringComparison.OrdinalIgnoreCase))return 1;
                root=GetDirectoryName(picker.FileName);
                if(wing)root=Combine(root,wingData);
            }
            Closed();
            bool rollback=Directory.Exists(Safe(syncDir));
            bool fresh=Exists(@".bt-radio\bluetooth-v2\"+marker);
            if(rollback || (!fresh && (Exists(syncHost) || Directory.Exists(State) || Exists(plugin)))){
                if(!Exists(plugin) || !Exists(syncHost))throw new IOException("Enable the installed Bluetooth-Radio.asi and check the receiver files before upgrading.");
                if(NeedsVise())throw new IOException("Repair VISE before upgrading.");
                string question=rollback?"Restore the previous Bluetooth Radio version?":"Update Bluetooth Radio to "+version+"? Your settings will be kept.";
                if(MessageBox.Show(question+"\n\n"+root,title,MessageBoxButtons.YesNo)!=DialogResult.Yes)return 0;
                UpdateSync(rollback);
                MessageBox.Show(rollback?"Previous version restored.":"Updated. Start "+(wing?"WingVIn":"VODKA")+" normally. Run Setup again to undo.",title);
                return 0;
            }
            if(Directory.Exists(State)){
                if(MessageBox.Show("Restore the installation from before this update?",title,MessageBoxButtons.YesNo)!=DialogResult.Yes)return 0;
                Undo();MessageBox.Show("Previous installation restored.",title);return 0;
            }
            bool add=NeedsVise();
            if(MessageBox.Show((wing?"Install":add?"Download and verify VISE 0.9.10, then install":"Keep existing VISE and install")+" Bluetooth Radio?\n\nCurrent radio files will be backed up.\n"+root,title,MessageBoxButtons.OKCancel)!=DialogResult.OK)return 0;
            Apply(add);
            MessageBox.Show((wing?"Installed. In WingVIn, open Mods, keep ReVISE on and turn the built-in Spotify Radio off. Then press Play.":"Installed. Open VODKA > Mods > VISE > Plugins and enable Bluetooth-Radio.asi. Launch normally.")+"\n\nRun Setup again to restore. Backup in "+State,title);
            return 0;
        }catch(Exception e){
            if(test)File.WriteAllText("setup-error.log",e.ToString());
            else MessageBox.Show(e.Message,title,MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 1;
        }
    }
}
