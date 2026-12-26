#include "../../src/controller_mapping.hpp"
#include <cassert>
#include <iostream>
using namespace fm::mapping;
int main(){
    Options opts;
    for(int i=0;i<16;++i){
        auto& map=opts.map[i];
        map[0]=louder; map[1]=next; map[2]=repeat;
        Input gestures;
        auto poll=[&](int t,bool pressed,int station=1){
            return gestures.poll(opts,station,t,pressed?masks[i]:0,i==1&&pressed?255:0,i==0&&pressed?255:0,320);
        };
        assert(!poll(0,true)&&!poll(100,false));
        assert(!poll(120,true)&&!poll(180,false)&&!poll(500,false)&&poll(501,false)==louder);
        assert(!poll(600,true)&&!poll(670,false)&&!poll(750,true)&&poll(810,false)==next);
        assert(!poll(820,false)&&!poll(900,true)&&!poll(1129,true)&&poll(1130,true)==repeat);
        assert(!poll(1800,true)&&!poll(1850,false));
        assert(!poll(1900,true)&&!poll(1940,false)&&!poll(1970,false,2)&&!poll(2010,true,2)&&!poll(2110,false,2));
        assert(!poll(2120,false,-1)&&!poll(2640,false));
        opts=Options{};
    }
    Input input;
    opts.threshold=80;opts.hold=500;
    auto rt=[&](int t,int x){return input.poll(opts,2,t,0,0,x,280);};
    assert(!rt(0,0)&&!rt(100,190)&&!rt(800,190)&&!rt(900,225)&&!rt(1399,230));
    assert(rt(1400,230)==forward && !rt(1550,230)&&rt(1650,230)==forward);
    std::cout<<"PASS all 16 inputs, 3 gestures, threshold, repeat, player change and release guard\n";
}
