// The position and length worked out from Telegram's player bar (src/telegram_clock.hpp). Portable.
#include "../../src/telegram_clock.hpp"
#include <cmath>
#include <cstdio>
#include <cstdlib>
#define REQUIRE(x) do { if (!(x)) { std::printf("FAIL line %d: %s\n", __LINE__, #x); std::exit(1); } } while (0)

int main()
{
    using namespace fm;
    REQUIRE(telegram_time(L"01:23") == 83 && telegram_time(L"1:02:03") == 3723 && telegram_time(L"00:00") == 0);
    REQUIRE(telegram_time(L"42%") < 0 && telegram_time(L"") < 0 && telegram_time(L"1:2") < 0 && telegram_time(L"1:2:3:44") < 0 &&
            telegram_time(L"12:34 AM") < 0 && telegram_time(L":12") < 0 && telegram_time(L"123") < 0);
    REQUIRE(telegram_percent(L"0%") == 0 && telegram_percent(L"100%") == 100);
    REQUIRE(telegram_percent(L"101%") < 0 && telegram_percent(L"%") < 0 && telegram_percent(L"5") < 0);

    for (const double length : {45.0, 200.0, 213.7, 3700.0}) {
        TelegramClock c;
        double at = 0, shown_at = -1, worst = 0;
        bool jumped = false, paused = false;
        const double step = 0.11;
        for (double t = 100; at < length; t += step) {
            const bool playing = !(at > length * 0.3 && !paused);
            if (!playing) {   // a pause of three seconds changes nothing
                const double was = c.position(t);
                for (int i = 0; i < 27; ++i, t += step) c.observe(t, int(at), int(std::lround(100 * at / length)), false);
                REQUIRE(std::fabs(c.position(t) - was) < 0.3);
                paused = true;
            }
            c.observe(t, int(at), int(std::lround(100 * at / length)), true);
            REQUIRE(std::fabs(c.position(t) - at) < 1.05);
            if (c.length() > 0) {
                if (shown_at < 0) shown_at = at;
                worst = std::max(worst, std::fabs(c.length() - length) / length);
            }
            at += step;
            if (!jumped && at > length * 0.5) { at = length * 0.7; jumped = true; }   // moved in Telegram
        }
        std::printf("length %.0f s: known after %.0f s, worst error %.1f%%, at the end %.2f s\n", length, shown_at, worst * 100,
                    std::fabs(c.length() - length));
        REQUIRE(shown_at > 0 && shown_at < std::max(15.0, length * 0.08) && worst < 0.055 && std::fabs(c.length() - length) < std::max(1.5, length * 0.006));
        c.reset();
        REQUIRE(!c.started() && c.length() == 0 && c.position(0) == 0);
    }
    std::puts("PASS: Telegram song position and length");
}
