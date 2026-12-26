// Exercise the actual source adapter against deterministic Win32 substitutes.
#include "../../src/bt_ring.hpp"
#include <cassert>
#include <string>
#include <iostream>
using HANDLE = void*;
using ULONGLONG = uint64_t;
constexpr int SYNCHRONIZE=1, MUTEX_MODIFY_STATE=2, FALSE=0, FILE_MAP_READ=4;
constexpr int WAIT_ABANDONED=128, WAIT_OBJECT_0=0;
static int result=0, refs=0;
static uint64_t now=500;
static bt_radio::Shared m{};
static bool up=false;
static uint64_t GetTickCount64(){return now;}
static HANDLE OpenMutexW(int,int,const wchar_t*) {if(!up)return nullptr; ++refs;return &m;}
static HANDLE OpenFileMappingW(int,int,const wchar_t*) {if(!up)return nullptr; ++refs;return &m;}
static void* MapViewOfFile(HANDLE,int,int,int,size_t n){assert(n==sizeof m);return &m;}
static void UnmapViewOfFile(const void*){}
static void CloseHandle(HANDLE){--refs;}
static int WaitForSingleObject(HANDLE,int ms){assert(ms==0);return result;}
static void ReleaseMutex(HANDLE){}
struct Source {
    unsigned channels=0,rate=0;
    std::string title,song;
    virtual ~Source()=default;
    virtual bool waiting()=0;
    virtual size_t read(int16_t*,size_t)=0;
};
#include "../../src/bt_source.inc"
int main(){
    {
        BluetoothSource source;
        assert(source.waiting() && refs==0);
        now=900; up=true; m.header={bt_radio::magic,12,bt_radio::prefill,900,1,0};
        m.samples[0]=123; m.samples[1]=-567;
        assert(!source.waiting() && refs==2);
        int16_t out[4800]{};
        assert(source.read(out,2400)==2400 && out[0]==123 && out[1]==-567);
        result=258; assert(source.waiting());
        assert(!source.get(out,480) && out[0]==123); // Worker retries without submitting silence.
        result=0; m.samples[4800]=432;
        assert(source.get(out,480) && out[0]==432);
        result=258;
        assert(source.read(out,2400)==2400 && out[0]==0 && out[1]==0);
        result=WAIT_ABANDONED; assert(source.waiting() && refs==0);
        result=0; now=2000; assert(source.waiting() && refs==0);
        now=2500; m.header={bt_radio::magic,13,bt_radio::prefill,2500,1,0};
        assert(!source.waiting() && refs==2);
        m.header.active=0; assert(source.waiting() && refs==0);
    }
    assert(refs==0);
    std::cout<<"PASS: source lifecycle, no receiver, busy/abandoned mutex, silence, shutdown, reconnect\n";
}
