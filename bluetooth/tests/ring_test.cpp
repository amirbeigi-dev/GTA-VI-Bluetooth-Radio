#include "../../src/bt_ring.hpp"
#include <cassert>
#include <iostream>
#include <random>
using namespace bt_radio;
int main() {
    static Shared m{};
    Reader reader;
    int16_t out[4800]{};
    assert(!reader.ready(m.header,100,2400));
    m.header = {magic,1,prefill-1,100,1,0};
    assert(!reader.ready(m.header,100,2400));
    m.header.frames = prefill;
    for (int i=0;i<48000;i++) {
        m.samples[2*i]=int16_t(i); m.samples[2*i+1]=int16_t(~i);
    }
    assert(reader.pull(m,100,out,2400));
    assert(out[0]==0 && out[1]==-1 && out[4798]==2399);
    assert(reader.pull(m,100,out,2400) && out[0]==2400);
    for(unsigned i=4800;i<prefill;i+=480)assert(reader.pull(m,100,out,480) && out[0]==int16_t(i));
    assert(!reader.pull(m,100,out,1));
    m.header.frames=47200+prefill;
    assert(reader.pull(m,102,out,2400));
    assert(out[0]==int16_t(47200) && out[1600]==0 && out[4798]==1599);
    assert(!reader.ready(m.header,451,2400));
    assert(!reader.ready(m.header,99,2400));
    m.header.generation=2; m.header.frames=prefill+100;
    assert(reader.pull(m,101,out,2400) && out[0]==100);
    m.header.active=0;
    assert(!reader.pull(m,101,out,2400));
    m.header.active=1; m.header.id=0;
    assert(!reader.pull(m,101,out,2400));
    m.header.id=magic;
    assert(!reader.ready(m.header,100,capacity+1));
    Reader second;
    assert(second.pull(m,100,out,2400) && out[0]==100);
    std::mt19937 rng(42);
    for (int pass=0;pass<20000;++pass) {
        Reader fresh;
        m.header.frames=uint64_t(prefill)+rng();
        const int frames=1+int(rng()%2400);
        assert(fresh.pull(m,100,out,frames));
        for(int j=0;j<frames;j++) {
            auto pos=(m.header.frames-prefill+j)%capacity;
            assert(out[2*j]==int16_t(pos) && out[2*j+1]==int16_t(~pos));
        }
    }
    // Same 10 ms packet producer and game clock, with bursts of missed
    // worker wakeups and late capture delivery. No synthetic silence is allowed.
    Reader live;
    uint64_t delivered=0, heard=0, wanted=0;
    m.header={magic,55,0,0,1,0};
    for(unsigned t=0;t<90000;t+=10){
        if(t%3000>=120){
            m.header.frames=(t+10)*48ULL;
            m.header.tick=t;
        }
        if(t%2300>=60){
            while(live.pull(m,t,out,480)){
                assert(out[0]==int16_t(delivered%capacity));
                delivered+=480;
            }
        }
        if(t>=400){
            wanted+=480;
            heard+=(std::min)(uint64_t(480),delivered-heard);
            assert(heard==wanted);
        }
    }
    assert(!live.ready(m.header,m.header.tick+700,480));
    m.header.frames+=480;
    m.header.tick+=710;
    assert(!live.ready(m.header,m.header.tick,480));
    m.header.frames+=prefill-480;
    assert(live.pull(m,m.header.tick,out,480));
    std::cout<<"PASS: simulated 90 seconds with 120ms capture bursts and 60ms reader stalls, no missing frames; stale restart waits for fresh PCM\n";
    std::cout<<"PASS: 20,000 randomized wrap reads, stereo order, prefill, stale data, restart, overrun, underflow, independent readers\n";
}
