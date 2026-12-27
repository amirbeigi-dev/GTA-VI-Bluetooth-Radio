// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;

namespace BTRadio {
sealed partial class Media {
    // Phone audio arrives over Bluetooth Classic, but AMS and MCS need a separate LE link.
    // Windows gives up on a single GATT query after a few seconds. A maintained
    // session waits until the paired phone is reachable, for as long as its audio is open.
    // It never opens A2DP, pairs a device or picks between several phones.
    sealed class PhoneLink : IDisposable {
        BluetoothLEDevice device;
        GattSession session;
        string tried="";
        internal bool Held=>session!=null;
        internal async Task Hold(string id,int rev,CancellationToken token){
            if(Matches(tried,id,true))return;
            Dispose();
            try{
                device=await OpenOnTray(id,null,rev,token);
                // A newer tray request cancels this one. Let the next pass try again.
                if(rev!=bindingRevision)return;
                tried=id;
                if(device==null){Host.Log("Phone link: access denied");return;}
                session=await GattSession.FromDeviceIdAsync(device.BluetoothDeviceId);
                if(session!=null && session.CanMaintainConnection){
                    session.MaintainConnection=true;
                    Host.Log("Phone link: waiting for phone");
                    return;
                }
                Host.Log("Phone link: not supported");
            }catch(OperationCanceledException){Release();throw;}
             catch(Exception e){tried=id;Host.Log("Phone link: "+e.HResult.ToString("X8"));}
            Release();
        }
        void Release(){
            try{session?.Dispose();}catch(Exception){Host.Log("Phone link closed");}
            session=null;
            device?.Dispose();
            device=null;
        }
        public void Dispose(){Release();tried="";}
    }

    // After a dropped link, wait for the phone again. A reachable phone without a
    // usable service gets three tries: iOS can list AMS late, once encryption is up.
    static bool Resume(bool held,bool dropped,bool manual,ref int misses){
        if(dropped){misses=0;return held;}
        return held && !manual && ++misses<3;
    }
    static void TestResume(){
        int misses=0;
        if(!Resume(true,false,false,ref misses) || !Resume(true,false,false,ref misses) ||
           Resume(true,false,false,ref misses))throw new Exception("Three automatic tries");
        if(!Resume(true,true,false,ref misses) || misses!=0 || !Resume(true,true,true,ref misses))
            throw new Exception("Wait again after a dropped link");
        if(Resume(true,false,true,ref misses) || Resume(false,true,false,ref misses))
            throw new Exception("No unrequested retry");
    }
}
}
