#include "../../src/trigger_pair.hpp"
#include <cassert>
#include <iostream>
int main(){
    for(int dir:{-1,1})for(int frame:{8,16,33,50}){
        fm::TriggerPair p;
        auto send=[&](int t,int d,int id=1){return p.poll(id,t,d<0?230:0,d>0?230:0);};
        assert(!send(0,dir,-1)&&!send(5,dir)&&!send(12,0));
        int events=0;
        for(int t=20;t<750;t+=frame){
            int r=send(t,(t<120 || (t>=220&&t<350))?dir:0);
            assert(!p.holding);
            if(r){assert(r==dir && t>=350);++events;}
        }
        assert(events==1);
        assert(!send(800,dir)&&!send(870,0)&&!send(1250,dir)&&!send(1320,0));
        assert(!send(1400,-dir)&&!send(1480,0));
        assert(!send(1520,-dir)&&!send(1800,-dir)&&p.holding&&!send(1850,0));
        assert(!send(1900,dir)&&!send(1950,0)&&!send(1960,0,2)&&!send(2000,dir,2)&&!send(2060,0,2));
        assert(!p.poll(2,2110,220,220)&&!send(2150,0,2)&&!send(2200,dir,2)&&!send(2250,0,2));
        assert(!send(2300,0,-1)&&!send(2350,dir)&&!send(2390,0));
    }
    std::cout<<"PASS: both directions, held pedals, stale taps, wheel exit, station switch, chords, 20-125 fps\n";
}
