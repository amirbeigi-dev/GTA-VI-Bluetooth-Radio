# SPDX-License-Identifier: GPL-3.0-or-later
# CI only. Run in a fresh Windows session without a receiver or game.
param([Parameter(Mandatory=$true)][string]$Reader)
$ErrorActionPreference = 'Stop'
$source = Get-Content -LiteralPath "$PSScriptRoot/../../receiver/Receiver.cs" -Raw
# Compile the test and internal producer in one assembly. Do not modify the producer.
$source += @'

namespace BTRadio {
    public static class BridgeContract {
        public static void Run(string reader) {
            using (var ack = new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\GTAVI.Bluetooth.TestRead.1"))
            using (var process = new Process()) {
                process.StartInfo.FileName = reader;
                process.StartInfo.UseShellExecute = false;
                using (var bridge = new Bridge()) {
                    short[] pcm = new short[960];
                    for (int i=0; i<480; ++i) {
                        pcm[2*i]=(short)(1+i);
                        pcm[2*i+1]=(short)(-1-i);
                    }
                    for (int n=0; n<101; ++n) bridge.Write(pcm,480);
                    if (!process.Start()) throw new Exception("Reader launch failed");
                    var timer = Stopwatch.StartNew();
                    while (!ack.WaitOne(50) && !process.HasExited && timer.ElapsedMilliseconds<6000) {
                        bridge.Write(pcm,480);
                    }
                }
                if (!process.WaitForExit(8500)) throw new Exception("Reader timeout");
                if (process.ExitCode!=0) throw new Exception("Native reader exit "+process.ExitCode);
                if (!ack.WaitOne(0)) throw new Exception("No acknowledgment");
            }
        }
    }
}
'@
Add-Type -TypeDefinition $source -ReferencedAssemblies 'System.dll','System.Core.dll'
[BTRadio.BridgeContract]::Run((Resolve-Path -LiteralPath $Reader).Path)
