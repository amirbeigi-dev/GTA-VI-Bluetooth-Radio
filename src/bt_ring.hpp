#pragma once
#include <algorithm>
#include <cstdint>
#include <cstring>

// Local\GTAVI.Bluetooth.PCM.1 -- one producer, independent readers.
// The named mutex guards both header and data. Never wait on the game thread.
namespace bt_radio {
constexpr uint32_t magic = 0x31525442; // BTR1
constexpr uint32_t capacity = 48000, prefill = 19200, max_lag = 38400;
struct Header {
    uint32_t id, generation;
    uint64_t frames, tick;
    uint32_t active, reserved;
};
static_assert(sizeof(Header) == 32);
struct Shared { Header header; int16_t samples[capacity * 2]; };
static_assert(sizeof(Shared) == 192032);

class Reader {
    uint32_t generation_ = 0;
    uint64_t at_ = 0;
    uint64_t floor_ = 0;
    bool primed_ = false;
public:
    bool ready(const Header& h, uint64_t now, size_t needed) {
        if (h.id != magic || h.active != 1 || h.tick > now || now - h.tick > 350 ||
            !h.generation || !needed || needed > capacity) {
            if (generation_ == h.generation) floor_ = h.frames;
            primed_ = false;
            return false;
        }
        if (!primed_ || generation_ != h.generation || at_ > h.frames ||
            h.frames - at_ > max_lag) {
            if (generation_ != h.generation || floor_ > h.frames) floor_ = 0;
            if (h.frames - floor_ < prefill) return false;
            at_ = h.frames - prefill;
            generation_ = h.generation;
            primed_ = true;
        }
        return h.frames - at_ >= needed;
    }
    bool pull(const Shared& m, uint64_t now, int16_t* dst, size_t n) {
        if (!ready(m.header, now, n)) return false;
        const auto pos = size_t(at_ % capacity);
        const auto first = (std::min)(n, capacity - pos);
        std::memcpy(dst, m.samples + pos * 2, first * 4);
        if (n > first) std::memcpy(dst + first * 2, m.samples, (n - first) * 4);
        at_ += n;
        return true;
    }
};
}
