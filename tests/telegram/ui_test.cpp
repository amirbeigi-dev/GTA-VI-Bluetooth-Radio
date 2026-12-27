// src/telegram_ui.cpp against the stand-in player: reading and seeking with its window open, covered, minimized and hidden.
#include "../../src/telegram_ui.hpp"
#include <windows.h>
#include <cmath>
#include <cstdarg>
#include <cstdio>
#include <filesystem>
#include <fstream>

static void logf(const char* f, ...) { va_list a; va_start(a, f); std::vprintf(f, a); va_end(a); std::puts(""); std::fflush(stdout); }
static std::filesystem::path g_state;
static double real_position(int* clicks = nullptr)
{
    for (int i = 0; i < 100; ++i, Sleep(10)) {
        std::ifstream f(g_state);
        double at;
        int n;
        if (f >> at >> n) { if (clicks) *clicks = n; return at; }
    }
    return -1;
}
static bool wait_time(fm::TelegramTime& t, int ms, bool with_length)
{
    for (; ms > 0; ms -= 50, Sleep(50)) {
        t = fm::telegram_ui_time();
        if (t.found && (!with_length || t.len_s > 0)) return true;
    }
    return false;
}

int wmain(int, wchar_t** argv)
{
    const auto dir = std::filesystem::absolute(argv[0]).parent_path();
    g_state = std::filesystem::temp_directory_path() / (L"telegram-player-" + std::to_wstring(GetCurrentProcessId()));
    std::wstring cmd = L"\"" + (dir / L"Telegram.exe").wstring() + L"\" \"" + g_state.wstring() + L"\"";
    STARTUPINFOW si{sizeof si};
    PROCESS_INFORMATION pi{};
    if (!CreateProcessW(nullptr, cmd.data(), nullptr, nullptr, FALSE, 0, nullptr, nullptr, &si, &pi)) { logf("no player"); return 1; }
    int bad = 0;
    const auto check = [&](bool ok, const char* what) { logf("%s: %s", ok ? "ok" : "FAIL", what); bad += !ok; };
    real_position();
    HWND w = nullptr;
    for (int i = 0; i < 100 && !(w = FindWindowW(nullptr, L"Telegram")); ++i) Sleep(100);
    fm::telegram_ui_track(&logf, L"Test Song", true);
    fm::TelegramTime t;
    check(wait_time(t, 15000, false), "the player bar is found");
    check(wait_time(t, 20000, true) && std::fabs(t.len_s - 200) < 12, "the song length is worked out");
    const auto seek = [&](double by, const char* what) {
        int before = 0, after = 0;
        real_position(&before);
        const double to = fm::telegram_ui_time().pos_s + by;
        const HWND front = GetForegroundWindow();
        POINT m0{}, m1{};
        GetCursorPos(&m0);
        const bool sent = fm::telegram_ui_seek(to);
        Sleep(700);
        GetCursorPos(&m1);
        const double at = real_position(&after);
        logf("  asked %.1f, player at %.1f, shown %.1f, length %.1f", to, at, fm::telegram_ui_time().pos_s, fm::telegram_ui_time().len_s);
        check(sent && after == before + 1 && std::fabs(at - to) < 3 && std::fabs(fm::telegram_ui_time().pos_s - at) < 1.5, what);
        check(GetForegroundWindow() == front && m0.x == m1.x && m0.y == m1.y, "  focus and mouse left alone");
    };
    seek(40, "seek forward");
    seek(-15, "seek back");
    HWND cover = CreateWindowExW(WS_EX_TOPMOST, L"STATIC", L"game", WS_POPUP | WS_VISIBLE, 0, 0, GetSystemMetrics(SM_CXSCREEN),
                                 GetSystemMetrics(SM_CYSCREEN), nullptr, nullptr, nullptr, nullptr);
    seek(20, "seek behind a full-screen window");
    ShowWindow(w, SW_MINIMIZE);
    Sleep(800);
    seek(20, "seek while minimized");
    // Found again from nothing while minimized.
    fm::telegram_ui_idle();
    Sleep(400);
    check(!fm::telegram_ui_time().found, "left alone when not the source");
    fm::telegram_ui_track(&logf, L"Test Song", true);
    check(wait_time(t, 15000, false), "found while minimized");
    ShowWindow(w, SW_RESTORE);
    ShowWindow(w, SW_HIDE);
    Sleep(800);
    seek(-30, "seek while closed to the tray");
    fm::telegram_ui_track(&logf, L"Another Song", true);
    check(!fm::telegram_ui_time().found || fm::telegram_ui_time().len_s == 0, "a new song starts over");
    DestroyWindow(cover);
    TerminateProcess(pi.hProcess, 0);
    WaitForSingleObject(pi.hProcess, 5000);
    Sleep(1500);
    check(!fm::telegram_ui_time().found, "Telegram closed: no position");
    fm::telegram_ui_stop();
    std::error_code ec;
    std::filesystem::remove(g_state, ec);
    logf(bad ? "%d check(s) failed" : "PASS: Telegram player bar", bad);
    return bad != 0;
}
