// SPDX-License-Identifier: GPL-3.0-or-later
// Real Win32 consumer for the test producer in Bridge.ps1. No audio devices.
#define NOMINMAX
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <string>
#include <iostream>
#include <memory>
#include <algorithm>
#include "../../../src/bt_commands.inc"
#include <vector>
#include "../../../src/bt_ring.hpp"

struct Source {
    unsigned channels = 0, rate = 0;
    std::string title, song;
    virtual ~Source() = default;
    virtual bool waiting() = 0;
    virtual size_t read(int16_t*, size_t) = 0;
};
#include "../../../src/bt_source.inc"

#include "../../../src/bt_meta.inc"
int main(int argc,char**) {
    if(argc==2){
        PhoneMetadata phone;
        for(int i=0;i<20;i++){
            if(phone.poll(GetTickCount64()) && phone.title=="Test" && phone.artist=="Artist" &&
                phone.duration==90000 && phone.position==32500 && phone.caps==15 &&
                phone.art && phone.art->size()==3 && (*phone.art)[2]==123){
                phone_event(L"Local\\GTAVI.Bluetooth.Toggle.1");
                phone_event(L"Local\\GTAVI.Bluetooth.Next.1");
                phone_seek(-13000);
                return 0;
            }
            Sleep(100);
        }
        return 8;
    }
    BluetoothSource source;
    const auto start = GetTickCount64();
    while (source.waiting()) {
        if (GetTickCount64() - start > 5000) return 2;
        Sleep(5);
    }
    int16_t out[4800]{};
    if (source.read(out, 2400) != 2400) return 3;
    for (int i = 0; i < 2400; ++i) {
        const int value = 1 + (i % 480);
        if (out[2*i] != value || out[2*i+1] != -value) return 4;
    }
    HANDLE ack = OpenEventW(EVENT_MODIFY_STATE, FALSE, L"Local\\GTAVI.Bluetooth.TestRead.1");
    if (!ack || !SetEvent(ack)) return 5;
    CloseHandle(ack);
    while (source.view) {
        if (GetTickCount64() - start > 7500) return 6;
        source.waiting();
        Sleep(5);
    }
    source.read(out, 2400);
    for (auto sample : out) if (sample != 0) return 7;
    std::cout << "PASS: C# to C++ sample order, detach and silence on Windows\n";
    return 0;
}
