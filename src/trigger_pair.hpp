#pragma once
#include <cstdint>

namespace fm {
// Both triggers must be released on entry. Dispatch on release so a second
// press that becomes a hold can still seek without also skipping.
struct TriggerPair {
    int source=-1, down=0, pending=0;
    uint64_t started=0, released=0;
    bool blocked=true, holding=false;
    int poll(int id,uint64_t now,int lt,int rt,int gap=320) {
        const bool neutral=lt<=25 && rt<=25;
        if(id<0 || source!=id || (lt>25 && rt>25)){
            *this={}; source=id; blocked=!neutral;
            return 0;
        }
        if(blocked){blocked=!neutral;return 0;}
        if(!down){
            if(now-released>uint64_t(gap))pending=0;
            down=rt>=65?1:lt>=65?-1:0;
            if(down){
                if(down!=pending)pending=0;
                started=now;
            }
            return 0;
        }
        if(now-started>=230){holding=true;pending=0;}
        if((down>0?rt:lt)>25)return 0;
        int tap=holding?0:down;
        holding=false;down=0;
        if(tap && pending==tap){pending=0;return tap;}
        pending=tap;released=now;
        return 0;
    }
};
}
