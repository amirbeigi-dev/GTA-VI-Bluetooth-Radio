// Included once after Source, in fm's anonymous namespace. Windows x64 only.
struct BluetoothSource final : Source {
    HANDLE mapping = nullptr, gate = nullptr;
    const bt_radio::Shared* view = nullptr;
    bt_radio::Reader cursor;
    ULONGLONG retry = 0;
    BluetoothSource() { channels = 2; rate = 48000; title = song = "Bluetooth"; }
    ~BluetoothSource() override { detach(); }
    void detach() {
        if (view) UnmapViewOfFile(view);
        if (mapping) CloseHandle(mapping);
        if (gate) CloseHandle(gate);
        mapping = gate = nullptr;
        view = nullptr;
        cursor = {};
    }
    bool get(int16_t* dst, size_t n) {
        const auto now = GetTickCount64();
        if (!view) {
            if (now < retry) return false;
            retry = now + 300;
            gate = OpenMutexW(SYNCHRONIZE | MUTEX_MODIFY_STATE, FALSE, L"Local\\GTAVI.Bluetooth.Gate.1");
            mapping = OpenFileMappingW(FILE_MAP_READ, FALSE, L"Local\\GTAVI.Bluetooth.PCM.1");
            if (mapping && gate) view = static_cast<const bt_radio::Shared*>(
                MapViewOfFile(mapping, FILE_MAP_READ, 0, 0, sizeof(bt_radio::Shared)));
            if (!view) { detach(); return false; }
        }
        const auto lock = WaitForSingleObject(gate, 0);
        if (lock == WAIT_ABANDONED) { ReleaseMutex(gate); detach(); return false; }
        if (lock != WAIT_OBJECT_0) return false;
        const auto h = view->header;
        const auto tick = GetTickCount64();
        const bool ok = dst ? cursor.pull(*view, tick, dst, n) : cursor.ready(h, tick, n);
        ReleaseMutex(gate);
        if (h.active != 1 || (tick > h.tick && tick - h.tick > 1000)) detach();
        return ok;
    }
    bool waiting() override { return !get(nullptr, 2400); }
    size_t read(int16_t* out, size_t frames) override {
        if (!get(out, frames)) std::fill_n(out, frames * 2, int16_t(0));
        return frames;
    }
};
