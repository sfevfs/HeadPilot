// Independent offline check for the two PodMotion AAP packet layouts.
// No radio, pipe or cursor access.
#include "../podmotion/head_pose.hpp"
#include "../podmotion/battery.hpp"
#include <cassert>
#include <iostream>

using Bytes=std::vector<std::uint8_t>;
Bytes build(bool compact, const std::array<double,6>& values) {
    Bytes data(std::begin(motion::sensor_header),std::end(motion::sensor_header));
    if (compact) data.insert(data.end(),{62,0,0x1a,60,16,0});
    else data.insert(data.end(),{64,0,0x3a,62,8,16,0x1a,58});
    auto q=head_pose::rotation_from_opentrack(values,16);
    Bytes block(58);
    block[0]=1;block[9]=3;
    int i=20;
    for(auto c:{q.x,q.y,q.z}) {
        const auto x=static_cast<std::uint16_t>(std::lround(c*32768));
        block[i++]=static_cast<std::uint8_t>(x);
        block[i++]=static_cast<std::uint8_t>(x>>8);
    }
    data.insert(data.end(),block.begin(),block.end());
    return data;
}
int main(){
    const auto axes=head_pose::calibrate({0,0,-1},{0,-1,0});
    const auto zero=head_pose::recenter(axes,{16,0,0,0,1});
    unsigned total=0;
    for (bool compact:{true,false}) {
        for (int i=-18;i<=18;i+=3) for(int j=-15;j<=15;j+=5) for(int k=-16;k<=16;k+=4){
            std::array<double,6> values={0,0,0,double(i),double(j),double(k)};
            Bytes packet=build(compact,values);
            const auto decoded=motion::decode(packet);
            assert(decoded.size()==1 && decoded[0].service==16);
            const auto actual=head_pose::opentrack(zero,decoded[0]);
            for(int a=3;a<6;++a)assert(std::abs(actual[a]-values[a])<.01);
            packet.pop_back();
            assert(motion::decode(packet).empty());
            ++total;
        }
    }
    airpods::BatteryLevels pct;
    assert(airpods::update_battery(Bytes{4,0,4,0,4,0,3,4,0,98,0,0,2,0,97,0,0,8,0,73,0,0},pct));
    assert(pct.left==98 && pct.right==97 && pct.charging_case==73);
    std::cout<<"PASS "<<total<<" synthetic angular samples (compact and nested), truncation rejection and battery parsing\n";
}
