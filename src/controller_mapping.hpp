#pragma once
#include <cstdint>
#include <string>
namespace fm::mapping {
enum Action { none, next, previous, pause, repeat, forward, rewind, louder, quieter, disabled };
inline constexpr const char* keys[]={"r2","l2","r1","l1","r3","l3","cross","circle","square","triangle","up","down","left","right","options","create"};
inline constexpr unsigned masks[]={0,0,512,256,128,64,4096,8192,16384,32768,1,2,4,8,16,32};
inline constexpr const char* names[]={"off","next","previous","pause","repeat","forward","rewind","louder","quieter","disabled"};
inline constexpr const char* labels[]={"","Next","Previous","Play / pause","Repeat","Seek forward","Seek back","Volume up","Volume down",""};
inline constexpr const char* gesture[]={"Single tap","Double tap","Hold"};
struct Options {
    int hold=230, threshold=25;
    Action map[16][3]={{none,next,forward},{none,previous,rewind}};
    bool owns(int i)const{return i<2 || map[i][0] || map[i][1] || map[i][2];}
    unsigned mask()const{
        unsigned bits=0;
        for(int i=2;i<16;i++)if(owns(i))bits|=masks[i];
        return bits;
    }
};
struct Button {
    bool blocked=true, down=false, held=false, pending=false, second=false;
    uint64_t began=0, released=0, again=0;
    Action poll(const Action* a,bool pressed,uint64_t now,int gap,int hold){
        if(blocked){blocked=pressed;return none;}
        Action fire=none;
        if(pending && now-released>uint64_t(gap)){pending=false;fire=a[0];}
        if(pressed && !down){
            began=now;held=false;second=pending;pending=false;
        }
        if(pressed && a[2]!=none && now-began>=uint64_t(hold)){
            const bool continuous=a[2]==forward||a[2]==rewind||a[2]==louder||a[2]==quieter;
            if(!held || (continuous && now>=again)){held=true;again=now+250;fire=a[2];}
        }
        if(!pressed && down && !held){
            if(second)fire=a[1];
            else if(a[1]!=none && gap>0){pending=true;released=now;}
            else fire=a[0];
        }
        down=pressed;
        return fire;
    }
};
struct Input {
    int source=-1;
    Button b[16]{};
    Action poll(const Options& opts,int id,uint64_t now,unsigned pad,int lt,int rt,int gap){
        if(id<0||source!=id){*this={};source=id;}
        if(id<0)return none;
        const int threshold=(opts.threshold*255+99)/100;
        if(lt>=threshold && rt>=threshold)b[0]=b[1]=Button{};
        Action result=none;
        for(int i=0;i<16;i++){
            if(!opts.owns(i))continue;
            bool pressed=i>=2?(pad&masks[i])!=0:(i?lt:rt)>=(b[i].down||b[i].blocked?threshold/2:threshold);
            auto action=b[i].poll(opts.map[i],pressed,now,gap,opts.hold);
            if(action!=none && action!=disabled && result==none)result=action;
        }
        return result;
    }
};
}
