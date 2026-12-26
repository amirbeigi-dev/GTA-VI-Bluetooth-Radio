// SPDX-License-Identifier: GPL-3.0-or-later
#define NOMINMAX
#include <windows.h>
#include <algorithm>
#include <cstdlib>
#include <string>
#include "../../src/bt_commands.inc"

int wmain(int argc, wchar_t **argv) {
    if (argc != 2) return 1;
    const std::wstring name(argv[1]);
    if (name == L"Forward" || name == L"Back") {
        phone_seek(name == L"Forward" ? 5000 : -5000);
    } else if (name == L"Play" || name == L"Pause" || name == L"Next" ||
               name == L"Previous" || name == L"Toggle") {
        phone_event((L"Local\\GTAVI.Bluetooth." + name + L".1").c_str());
    } else return 2;
    return 0;
}
