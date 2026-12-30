#include "../../src/runner_layout.hpp"
#include <cstdio>
#define CHECK(x) do { if (!(x)) { std::printf("FAIL %s\n", #x); return 1; } } while (0)
int main() {
    using namespace fm;
    CHECK(receiver_runner(L"C:\\VODKA\\Vodka.exe", L"C:\\vodka\\plugins"));
    CHECK(!receiver_runner(L"C:\\VODKA\\vodka.exe", L"C:\\other\\plugins"));
    CHECK(!receiver_runner(L"C:\\VODKA\\larp.exe", L"C:\\VODKA\\plugins"));
    CHECK(receiver_runner(L"D:\\WingVIn\\WingVIn.exe", L"D:\\WingVIn\\mods\\.pengvin\\data\\vise\\user-plugins"));
    // The loader may pass forward slashes or a long path.
    CHECK(wingvin_runner(L"\\\\?\\D:\\Games/WingVIn/mods/.pengvin/data/vise/user-plugins/"));
    CHECK(!vodka_runner(L"D:\\WingVIn\\WingVIn.exe", L"D:\\WingVIn\\mods\\.pengvin\\data\\vise\\user-plugins"));
    CHECK(!receiver_runner(L"D:\\WingVIn\\WingVIn.exe", L"D:\\WingVIn\\plugins"));
    CHECK(!receiver_runner(L"", L""));
    std::puts("PASS: runner layouts");
}
