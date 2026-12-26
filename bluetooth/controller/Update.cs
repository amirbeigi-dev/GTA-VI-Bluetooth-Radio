// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using static System.IO.Path;
static partial class Setup {
    const string backup=@".bt-radio\trigger-022";
    static void Patch(bool undo){
        Closed();
        var target=Safe(plugin);
        if(!Exists(plugin)||!Exists(@"plugins\gta6-custom-radio\BluetoothRadio.exe")||Exists(old))
            throw new IOException("Enable Bluetooth-Radio.asi in VODKA first, then close VODKA.");
        var dir=Safe(backup);
        var temp=Safe(@".bt-radio\trigger-stage-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        var next=Combine(temp,"new.bin");
        var original=Combine(temp,"prior.bin");
        if(undo){
            var receipt=File.ReadAllLines(Safe(backup+@"\receipt"));
            File.Copy(Safe(backup+@"\prior.bin"),next);
            if(receipt.Length!=2||Hash(next)!=receipt[0]||Hash(target)!=receipt[1])throw new IOException("Plugin changed. Original preserved in "+dir);
        }else{
            using(var resource=Assembly.GetExecutingAssembly().GetManifestResourceStream("Plugin.bin"))
            using(var file=File.Create(next))resource.CopyTo(file);
        }
        string prior=Hash(target),after=Hash(next);
        File.WriteAllLines(Combine(temp,"receipt"),new[]{prior,after});
        Closed();
        File.Replace(next,target,original);
        try{
            if(Hash(original)!=prior || Hash(target)!=after)throw new IOException("Check failed");
            if(undo)Directory.Move(dir,dir+"-restored-"+Guid.NewGuid().ToString("N"));
            else Directory.Move(temp,dir);
        }catch{File.Replace(original,target,null);throw;}
    }
    internal static int UpdateTriggers(string[] args){
        bool test=args.Length==1 && args[0]=="--test";
        try{
            if(test){
                root=Combine(GetTempPath(),"Controller "+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Safe(@"plugins\gta6-custom-radio"));
                try{
                    File.WriteAllText(Safe(plugin),"original");
                    File.WriteAllText(Safe(@"plugins\gta6-custom-radio\BluetoothRadio.exe"),"fixture");
                    Patch(false);
                    if(new FileInfo(Safe(plugin)).Length<50000)throw new Exception("Missing payload");
                    Patch(true);
                    if(File.ReadAllText(Safe(plugin))!="original")throw new Exception("Restore failed");
                }finally{Directory.Delete(root,true);}
                return 0;
            }
            using(var picker=new OpenFileDialog{Title="Select vodka.exe",Filter="VODKA|vodka.exe"}){
                if(picker.ShowDialog()!=DialogResult.OK)return 0;
                if(!GetFileName(picker.FileName).Equals("vodka.exe",StringComparison.OrdinalIgnoreCase))return 1;
                root=GetDirectoryName(picker.FileName);
            }
            bool undo=Directory.Exists(Safe(backup));
            if(MessageBox.Show(undo?"Restore the previous radio plugin?":"Back up and update Bluetooth-Radio.asi for double-tap controls?",title,MessageBoxButtons.YesNo)!=DialogResult.Yes)return 0;
            Patch(undo);
            MessageBox.Show(undo?"Restored.":"Ready. Open the car radio wheel, then double-tap R2 or L2. Run again to undo.",title);
            return 0;
        }catch(Exception ex){
            if(test)File.WriteAllText("hotfix-error.txt",ex.ToString());else MessageBox.Show(ex.Message,title);
            return 1;
        }
    }
}
static class PatchEntry { [STAThread]static int Main(string[] args)=>Setup.UpdateTriggers(args); }
