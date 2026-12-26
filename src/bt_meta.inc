// Read the companion snapshot on the audio worker, never on a game tick.
// Offsets and encoding match Media.Publish. Audio and metadata have independent locks.
struct PhoneSnapshot {
    uint32_t magic, caps, duration, position, image, size;
    uint64_t tick;
    char state[256], title[256], artist[256];
    uint8_t bytes[520000];
};
static_assert(offsetof(PhoneSnapshot,bytes)==800);
struct PhoneMetadata {
    ULONGLONG next=0;
    uint32_t image=0, caps=0, duration=0, position=0;
    std::string title, artist, device;
    std::shared_ptr<const std::vector<uint8_t>> art;
    bool poll(ULONGLONG now) {
        if(now<next)return false;
        next=now+300;
        HANDLE gate=OpenMutexW(SYNCHRONIZE|MUTEX_MODIFY_STATE,FALSE,L"Local\\GTAVI.Bluetooth.MetaGate.2");
        HANDLE map=OpenFileMappingW(FILE_MAP_READ,FALSE,L"Local\\GTAVI.Bluetooth.Info.2");
        auto p=map && gate ? static_cast<const PhoneSnapshot*>(MapViewOfFile(map,FILE_MAP_READ,0,0,sizeof(PhoneSnapshot))) : nullptr;
        bool good=false;
        if(p){
            const auto lock=WaitForSingleObject(gate,0);
            if(lock==WAIT_OBJECT_0 || lock==WAIT_ABANDONED){
                const auto tick=GetTickCount64();
                if(lock==WAIT_OBJECT_0 && p->magic==0x32495442 && p->tick<=tick && tick-p->tick<2500
                    && !p->title[255] && !p->artist[255] && !p->state[255]){
                    device=p->state;
                    caps=p->caps; duration=p->duration; position=(std::min)(p->position,duration);
                    title=p->title[0]?p->title:"Bluetooth";
                    artist=p->title[0]?p->artist:p->state;
                    if(p->image!=image) {
                        art.reset(); image=p->image;
                        if(image && p->size && p->size<=sizeof(p->bytes))
                            art=std::make_shared<std::vector<uint8_t>>(p->bytes,p->bytes+p->size);
                    }
                    good=true;
                }
                ReleaseMutex(gate);
            } else if(lock==WAIT_TIMEOUT) {
                UnmapViewOfFile(p);CloseHandle(map);CloseHandle(gate);return false;
            }
            UnmapViewOfFile(p);
        }
        if(map)CloseHandle(map);
        if(gate)CloseHandle(gate);
        if(!good){device="Not connected";caps=duration=position=image=0;art.reset();title="Bluetooth";artist="Waiting for receiver";}
        return true;
    }
};
