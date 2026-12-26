// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using static System.IO.Path;
static partial class Setup {
    const string backup=@".bt-radio\passive-030", receiver=@"plugins\gta6-custom-radio\BluetoothRadio.exe";
    static void Update(bool undo){
        Closed();
        var targets=new[]{Safe(receiver),Safe(plugin)};
        if(!Exists(plugin)||!Exists(receiver)||Exists(old))throw new IOException("Enable the installed Bluetooth-Radio.asi first, then close VODKA.");
        var dir=Safe(backup);
        var temp=Safe(@".bt-radio\stage-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        var check=new string[4];
        var recorded=undo?File.ReadAllLines(Safe(backup+@"\receipt")):null;
        for(int i=0;i<2;i++){
            var next=Combine(temp,i+".new");
            if(undo)File.Copy(Safe(backup+"\\"+i+".old"),next);
            else using(var data=Assembly.GetExecutingAssembly().GetManifestResourceStream(i==0?"Receiver.bin":"Plugin.bin"))
            using(var file=File.Create(next))data.CopyTo(file);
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
            if(undo)Directory.Move(dir,dir+"-restored-"+Guid.NewGuid().ToString("N"));
            else Directory.Move(temp,dir);
        }catch{
            while(done>0){--done;File.Replace(Combine(temp,done+".old"),targets[done],null);}
            throw;
        }
    }
    internal static int Upgrade(string[] args){
        bool test=args.Length==1 && args[0]=="--test";
        try{
            if(test){
                root=Combine(GetTempPath(),"Radio Patch "+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(GetDirectoryName(Safe(receiver)));
                try{
                    File.WriteAllText(Safe(plugin),"original");
                    File.WriteAllText(Safe(receiver),"fixture");
                    Update(false);
                    if(new FileInfo(Safe(plugin)).Length<50000 || new FileInfo(Safe(receiver)).Length<10000)throw new Exception("Missing payload");
                    Update(true);
                    if(File.ReadAllText(Safe(plugin))!="original" || File.ReadAllText(Safe(receiver))!="fixture")throw new Exception("Restore failed");
                }finally{Directory.Delete(root,true);}
                return 0;
            }
            using(var picker=new OpenFileDialog{Title="Select vodka.exe",Filter="VODKA|vodka.exe"}){
                if(picker.ShowDialog()!=DialogResult.OK)return 0;
                if(!GetFileName(picker.FileName).Equals("vodka.exe",StringComparison.OrdinalIgnoreCase))return 1;
                root=GetDirectoryName(picker.FileName);
            }
            bool undo=Directory.Exists(Safe(backup));
            if(MessageBox.Show(undo?"Restore the previous plugin and receiver?":"Back up and update the receiver and radio plugin? Bluetooth will listen for incoming connections only.",title,MessageBoxButtons.YesNo)!=DialogResult.Yes)return 0;
            Update(undo);
            MessageBox.Show(undo?"Restored.":"Start VODKA and select this PC from the phone. Controls > Controller Mapping adjusts wheel gestures. Run again to undo.",title);
            return 0;
        }catch(Exception ex){
            if(test)File.WriteAllText("hotfix-error.txt",ex.ToString());else MessageBox.Show(ex.Message,title);
            return 1;
        }
    }
}
static class PatchEntry { [STAThread]static int Main(string[] args)=>Setup.Upgrade(args); }
