// telegram_clock.hpp  --  a song's position and length from what Telegram Desktop's player bar shows: the time played
// ("01:23") and its slider in whole percent. The length isn't shown anywhere, so it is narrowed down: at 1:00 and 30%
// the song is between 197 and 203 s long, and every look leaves less room.
#pragma once
#include <algorithm>
#include <cwchar>
#include <string>

namespace fm {

// "01:23" or "1:02:03" -> seconds; -1 if it isn't a time (Telegram shows "42%" there while it downloads a song).
inline int telegram_time(const std::wstring& t)
{
    int part[3] = {}, n = 0, digits = 0;
    for (const wchar_t c : t) {
        if (c >= L'0' && c <= L'9') {
            if (++digits > 2) return -1;
            part[n] = part[n] * 10 + (c - L'0');
        } else if (c == L':' && digits && n < 2) {
            ++n;
            digits = 0;
        } else return -1;
    }
    if (n < 1 || digits != 2) return -1;
    return n == 1 ? part[0] * 60 + part[1] : (part[0] * 60 + part[1]) * 60 + part[2];
}

// "42%" -> 42; -1 if it isn't a percentage.
inline int telegram_percent(const std::wstring& t)
{
    int v = 0;
    size_t i = 0;
    for (; i < t.size() && t[i] >= L'0' && t[i] <= L'9'; ++i) v = std::min(v * 10 + (t[i] - L'0'), 1000);
    return i && i + 1 == t.size() && t[i] == L'%' && v <= 100 ? v : -1;
}

class TelegramClock {
public:
    void reset() { *this = {}; }
    // One look at the player bar, `now` in seconds on any steady clock.
    void observe(double now, int shown_s, int percent, bool playing)
    {
        const bool first = shown_ < 0, ticked = !first && playing && playing_ && shown_s == shown_ + 1;
        const double gap = now - seen_at_;
        if (first || shown_s != shown_ || playing != playing_) {
            // Between two looks one second apart, the second began within the last gap; else it is anywhere in it.
            slack_ = ticked && gap < 0.6 ? gap : 1.0;
            if (playing != playing_ && shown_s == shown_) offset_ = position(now) - shown_s;
            else offset_ = 0;
            base_at_ = now;
        }
        shown_ = shown_s;
        playing_ = playing;
        seen_at_ = now;
        if (percent < 1) return;
        // The slider runs up to 0.2 s ahead of the sound while it moves.
        const double from = position(now), least = std::max(double(shown_), from - 0.1), most = std::min(from + slack_, shown_ + 1.0) + 0.3;
        const double lo = least * 100.0 / (percent + 0.5), hi = most * 100.0 / (percent - 0.5);
        const double nlo = std::max(lo_, lo), nhi = hi_ > 0 ? std::min(hi_, hi) : hi;
        if (nlo <= nhi) { lo_ = nlo; hi_ = nhi; misses_ = 0; }
        else if (++misses_ >= 3) { lo_ = lo; hi_ = hi; misses_ = 0; }   // a jump, seen halfway: start over
    }
    bool started() const { return shown_ >= 0; }
    double position(double now) const
    {
        if (shown_ < 0) return 0;
        return shown_ + std::clamp(offset_ + (playing_ ? now - base_at_ : 0.0), 0.0, 0.99);
    }
    double rough_length() const { return hi_ > 0 ? (lo_ + hi_) / 2 : 0; }   // good enough to move the slider by
    double length() const { return hi_ > 0 && hi_ - lo_ <= rough_length() * 0.1 ? rough_length() : 0; }   // to show; 0 = not yet

private:
    int shown_ = -1, misses_ = 0;
    bool playing_ = false;
    double base_at_ = 0, seen_at_ = 0, offset_ = 0, slack_ = 1.0, lo_ = 0, hi_ = 0;
};

} // namespace fm
