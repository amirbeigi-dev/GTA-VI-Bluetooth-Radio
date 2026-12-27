// telegram_ui.hpp  --  the position in the song playing in Telegram Desktop, and moving it.
// Telegram gives Windows' media controls no times and takes no seek requests. Its player bar shows both to screen
// readers (UI Automation): the time played and the slider. This reads them, and moves the slider with a click sent to
// Telegram's window alone: your mouse, the game's focus and Telegram's place behind the game stay as they are.
#pragma once
#include <string>

namespace fm {

using LogFn = void (*)(const char* fmt, ...);

struct TelegramTime {
    bool found = false;      // the player bar is read and the slider can be moved
    double pos_s = 0;
    double len_s = 0;        // 0 until it is known well enough (some seconds into the song)
};

// The song Windows lists for Telegram. Call often; reads the window on a thread of its own, started by the first call.
void telegram_ui_track(LogFn log, const std::wstring& title, bool playing);
void telegram_ui_idle();     // Telegram isn't the source now: leave its window alone
void telegram_ui_stop();
TelegramTime telegram_ui_time();
bool telegram_ui_seek(double to_s);   // false = the player bar isn't found

} // namespace fm
