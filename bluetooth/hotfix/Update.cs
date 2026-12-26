// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using static System.IO.Path;

static partial class Setup {
    const string receiver=@"plugins\gta6-custom-radio\BluetoothRadio.exe";
    const string folder=@".bt-radio\connection-fix-021";
    static string Edit(string raw){
        var header=new Regex(@"(?im)^[ \t]*\[([^\]\r\n]+)\][^\r\n]*");
        var flag=new Regex(@"(?im)^([ \t]*)(?:update_reminder|check_updates)[ \t]*=[^\r\n]*");
        var sections=header.Matches(raw).Cast<Match>().ToArray();
        var nl=raw.Contains("\r\n")?"\r\n":"\n";
        bool found=false;
        for(int i=sections.Length-1;i>=0;i--){
            var m=sections[i];
            if(!m.Groups[1].Value.Trim().Equals("vise",StringComparison.OrdinalIgnoreCase))continue;
            found=true;
            int start=m.Index+m.Length, end=i+1<sections.Length?sections[i+1].Index:raw.Length;
            string body=raw.Substring(start,end-start);
            body=flag.IsMatch(body)?flag.Replace(body,"${1}update_reminder=false"):nl+"update_reminder=false"+body;
            raw=raw.Substring(0,start)+body+raw.Substring(end);
        }
        return found?raw:raw+nl+"[vise]"+nl+"update_reminder=false"+nl;
    }
    static void Change(bool restore){
        Closed();
        string exe=Safe(receiver),ini=Safe("vise.ini"),dir=Safe(folder);
        if(!File.Exists(exe)||!variants.Take(4).Any(Exists))throw new IOException("Install Bluetooth Radio 0.2.0-alpha.1 first.");
        string work=Safe(@".bt-radio\work-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        string next=Combine(work,"receiver.new"),config=Combine(work,"ini.new");
        bool existed=File.Exists(ini),remove=false;
        string oldExe=Combine(work,"receiver.old"),oldIni=Combine(work,"ini.old");
        if(restore){
            var hashes=File.ReadAllLines(Safe(folder+@"\receipt"));
            if(hashes.Length!=4 || Hash(exe)!=hashes[0] || !existed || Hash(ini)!=hashes[1])
                throw new IOException("Files changed since update. Backup kept in "+dir);
            File.Copy(Safe(folder+@"\receiver.old"),next);
            remove=hashes[3]=="-";
            if(!remove)File.Copy(Safe(folder+@"\ini.old"),config);
            if(Hash(next)!=hashes[2]||(!remove&&Hash(config)!=hashes[3]))throw new IOException("Backup mismatch");
        }else{
            if(Directory.Exists(dir))throw new IOException("Already applied");
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Receiver.bin"))
            using(var output=File.Create(next))stream.CopyTo(output);
            // Preserve legacy ANSI/UTF-8 bytes, BOM and line endings.
            var bytes=existed?File.ReadAllBytes(ini):new byte[0];
            var encoding=Encoding.GetEncoding(28591);
            if(bytes.Contains((byte)0))throw new IOException("Unsupported vise.ini encoding");
            int offset=bytes.Take(3).SequenceEqual(new byte[]{239,187,191})?3:0;
            File.WriteAllBytes(config,bytes.Take(offset).Concat(encoding.GetBytes(Edit(encoding.GetString(bytes,offset,bytes.Length-offset)))).ToArray());
        }
        var check=new[]{Hash(next),remove?"-":Hash(config),Hash(exe),existed?Hash(ini):"-"};
        File.WriteAllLines(Combine(work,"receipt"),check);
        Closed();
        File.Replace(next,exe,oldExe);
        try {
            if(remove)File.Move(ini,oldIni);
            else if(existed)File.Replace(config,ini,oldIni);
            else File.Move(config,ini);
            try{
                if(Hash(exe)!=check[0]||Hash(oldExe)!=check[2]||(!remove&&Hash(ini)!=check[1])||(existed&&Hash(oldIni)!=check[3]))throw new IOException("Verification failed");
                if(restore)Directory.Move(dir,dir+"-restored-"+Guid.NewGuid().ToString("N"));
                else Directory.Move(work,dir);
            }catch{
                if(!remove)File.Move(ini,config);
                if(existed)File.Move(oldIni,ini);
                throw;
            }
        }catch{File.Replace(oldExe,exe,null);throw;}
    }
    internal static void PatchTest(){
        root=Combine(GetTempPath(),"Bluetooth Test "+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(GetDirectoryName(Safe(receiver)));
        try {
            File.WriteAllText(Safe(plugin),"fixture");
            File.WriteAllText(Safe(receiver),"original");
            foreach(string value in new string[]{null,"[vise]\nenable_overlay=true\n","[vise]\r\ncheck_updates=1\r\n[other]\r\ncheck_updates=1\r\n"}){
                if(value!=null)File.WriteAllText(Safe("vise.ini"),value,Encoding.UTF8);
                Change(false);
                string edited=File.ReadAllText(Safe("vise.ini"));
                if(!edited.Contains("update_reminder=false")||Edit(edited)!=edited||Hash(Safe(receiver))==Hash(Safe(folder+@"\receiver.old")))throw new Exception("Patch");
                if(value!=null && value.Contains("[other]")&&!edited.Contains("[other]\r\ncheck_updates=1"))throw new Exception("Scope");
                Change(true);
                if(File.ReadAllText(Safe(receiver))!="original" || (value==null?Exists("vise.ini"):File.ReadAllText(Safe("vise.ini"))!=value))throw new Exception("Restore");
            }
        }finally{Directory.Delete(root,true);}
    }
    internal static int Hotfix(string[] args){
        bool test=args.Length==1&&args[0]=="--test";
        try{
            if(test){PatchTest();return 0;}
            using(var picker=new OpenFileDialog{Title="Select vodka.exe",Filter="VODKA|vodka.exe"}){
                if(picker.ShowDialog()!=DialogResult.OK)return 0;
                if(!GetFileName(picker.FileName).Equals("vodka.exe",StringComparison.OrdinalIgnoreCase))return 1;
                root=GetDirectoryName(picker.FileName);
            }
            bool undo=Directory.Exists(Safe(folder));
            if(MessageBox.Show(undo?"Restore the previous receiver and VISE reminder setting?":"Update Bluetooth Radio and switch off the VISE update reminder? Original files will be backed up.",title,MessageBoxButtons.YesNo)!=DialogResult.Yes)return 0;
            Change(undo);
            MessageBox.Show(undo?"Previous files restored.":"Updated. Start VODKA normally. Run this update again to restore.",title);
            return 0;
        }catch(Exception e){
            if(test)File.WriteAllText("hotfix-error.txt",e.ToString());
            else MessageBox.Show(e.Message,title);
            return 1;
        }
    }
}
static class PatchEntry { [STAThread]static int Main(string[] args)=>Setup.Hotfix(args); }
