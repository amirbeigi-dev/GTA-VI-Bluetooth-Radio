// SPDX-License-Identifier: GPL-3.0-or-later
static void phone_event(const wchar_t* name) {
    if (HANDLE ev = OpenEventW(EVENT_MODIFY_STATE, FALSE, name)) {
        SetEvent(ev);
        CloseHandle(ev);
    }
}
static void phone_seek(int ms) {
    if(!ms)return;
    if(HANDLE amount=OpenSemaphoreW(SEMAPHORE_MODIFY_STATE,FALSE,ms>0?
        L"Local\\GTAVI.Bluetooth.Forward.Seconds":L"Local\\GTAVI.Bluetooth.Back.Seconds")){
        const int seconds=std::clamp(ms/1000,-20,20);
        ReleaseSemaphore(amount,seconds?std::abs(seconds):1,nullptr);
        CloseHandle(amount);
    }
    phone_event(ms>0?L"Local\\GTAVI.Bluetooth.Forward.1":L"Local\\GTAVI.Bluetooth.Back.1");
}
