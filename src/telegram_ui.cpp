// telegram_ui.cpp  --  Telegram Desktop's player bar through UI Automation (see telegram_ui.hpp).
#include "telegram_ui.hpp"
#include "telegram_clock.hpp"

#include <windows.h>
#include <oleauto.h>
#include <tlhelp32.h>
#include <UIAutomation.h>
#include <wrl/client.h>

#include <algorithm>
#include <atomic>
#include <cmath>
#include <mutex>
#include <set>
#include <thread>
#include <vector>

namespace fm {
namespace {

using Microsoft::WRL::ComPtr;

std::mutex g_mu;
std::thread g_thread;            // started and joined by the player controller's thread only
std::atomic<bool> g_quit{false};
LogFn g_log = nullptr;
// Under g_mu:
std::wstring g_title;
bool g_active = false, g_playing = false, g_found = false;
double g_seek_to = -1;           // where to move the song, -1 = nowhere
TelegramClock g_clock;

double now_s() { return GetTickCount64() / 1000.0; }

std::wstring name_of(IUIAutomationElement* e, HRESULT* hr = nullptr)
{
    BSTR b = nullptr;
    const HRESULT r = e->get_CurrentName(&b);
    if (hr) *hr = r;
    std::wstring s = SUCCEEDED(r) && b ? std::wstring(b, SysStringLen(b)) : std::wstring();
    SysFreeString(b);
    return s;
}

struct Bar {
    HWND window = nullptr;
    ComPtr<IUIAutomationElement> root, slider, time;
    ComPtr<IUIAutomationValuePattern> value;
};

std::vector<HWND> telegram_windows()
{
    struct Search { std::set<DWORD> pids; std::vector<HWND> shown, hidden; } s;
    if (HANDLE snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0); snap != INVALID_HANDLE_VALUE) {
        PROCESSENTRY32W pe{sizeof pe};
        for (BOOL ok = Process32FirstW(snap, &pe); ok; ok = Process32NextW(snap, &pe))
            if (!_wcsicmp(pe.szExeFile, L"Telegram.exe")) s.pids.insert(pe.th32ProcessID);
        CloseHandle(snap);
    }
    if (s.pids.empty()) return {};
    EnumWindows([](HWND w, LPARAM p) -> BOOL {
        auto& s = *reinterpret_cast<Search*>(p);
        DWORD pid = 0;
        GetWindowThreadProcessId(w, &pid);
        wchar_t cls[64] = {};
        if (s.pids.count(pid) && GetClassNameW(w, cls, 64) && !wcsncmp(cls, L"Qt", 2))
            (IsWindowVisible(w) ? s.shown : s.hidden).push_back(w);
        return TRUE;
    }, reinterpret_cast<LPARAM>(&s));
    s.shown.insert(s.shown.end(), s.hidden.begin(), s.hidden.end());   // closed to the tray: its window is only hidden
    return s.shown;
}

std::vector<ComPtr<IUIAutomationElement>> find_type(IUIAutomation* uia, IUIAutomationElement* under, CONTROLTYPEID type)
{
    std::vector<ComPtr<IUIAutomationElement>> out;
    VARIANT v;
    VariantInit(&v);
    v.vt = VT_I4;
    v.lVal = type;
    ComPtr<IUIAutomationCondition> c;
    ComPtr<IUIAutomationElementArray> all;
    int n = 0;
    if (FAILED(uia->CreatePropertyCondition(UIA_ControlTypePropertyId, v, &c)) ||
        FAILED(under->FindAll(TreeScope_Descendants, c.Get(), &all)) || !all) return out;
    all->get_Length(&n);
    for (int i = 0; i < n; ++i) {
        ComPtr<IUIAutomationElement> e;
        if (SUCCEEDED(all->GetElement(i, &e)) && e) out.push_back(std::move(e));
    }
    return out;
}

// The player bar: the slider whose parent also shows this song's name and a time. Telegram has other sliders (its
// volume, playback speed, videos), and names the bar's in its own language or not at all. A wider parent shows the
// same texts, so the one with the least in it is the bar.
bool find_bar(IUIAutomation* uia, const std::wstring& title, Bar& bar)
{
    ComPtr<IUIAutomationTreeWalker> walker;
    if (title.empty() || FAILED(uia->get_RawViewWalker(&walker))) return false;
    for (HWND w : telegram_windows()) {
        ComPtr<IUIAutomationElement> root;
        if (g_quit) return false;
        if (FAILED(uia->ElementFromHandle(w, &root)) || !root) continue;
        size_t least = 0;
        for (auto& slider : find_type(uia, root.Get(), UIA_SliderControlTypeId)) {
            ComPtr<IUIAutomationElement> parent, time;
            if (g_quit) return false;
            if (FAILED(walker->GetParentElement(slider.Get(), &parent)) || !parent) continue;
            bool named = false;
            const auto texts = find_type(uia, parent.Get(), UIA_TextControlTypeId);
            const size_t size = texts.size() + find_type(uia, parent.Get(), UIA_SliderControlTypeId).size();
            if (least && size >= least) continue;
            for (auto& text : texts) {
                const std::wstring s = name_of(text.Get());
                if (!time && (telegram_time(s) >= 0 || telegram_percent(s) >= 0)) time = text;
                else if (s.find(title) != std::wstring::npos) named = true;
            }
            ComPtr<IUIAutomationValuePattern> value;
            if (!time || !named || FAILED(slider->GetCurrentPatternAs(UIA_ValuePatternId, IID_PPV_ARGS(&value))) || !value) continue;
            bar = {w, root, slider, time, value};
            least = size;
        }
        if (least) return true;
    }
    return false;
}

// Clicks the slider at a part (0..1) of its length. Sent to the window's own queue, placed from its elements'
// distances: a minimized window's place on the screen means nothing.
bool click(const Bar& bar, double part)
{
    RECT r{}, o{};
    if (FAILED(bar.slider->get_CurrentBoundingRectangle(&r)) || FAILED(bar.root->get_CurrentBoundingRectangle(&o))) return false;
    const int w = r.right - r.left, h = r.bottom - r.top;
    if (w < 20 || h < 1) return false;
    const int x = r.left - o.left + std::clamp(int(std::lround(part * w)), 0, w - 1), y = r.top - o.top + h / 2;
    if (x < 0 || y < 0) return false;
    const LPARAM at = MAKELPARAM(x, y);
    // Up is sent even if the thread is about to stop: never leave Telegram with its button held.
    return PostMessageW(bar.window, WM_LBUTTONDOWN, MK_LBUTTON, at) && PostMessageW(bar.window, WM_LBUTTONUP, 0, at);
}

void work()
{
    const bool com = SUCCEEDED(CoInitializeEx(nullptr, COINIT_MULTITHREADED));
    SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);   // real pixels, as Telegram counts them
    {
        ComPtr<IUIAutomation> uia;
        if (FAILED(CoCreateInstance(__uuidof(CUIAutomation8), nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&uia))) && g_log)
            g_log("telegram: UI Automation isn't available: no song position");
        ComPtr<IUIAutomation2> limits;
        if (uia && SUCCEEDED(uia.As(&limits))) {   // a Telegram that hangs must not hold the game's exit
            limits->put_ConnectionTimeout(1000);
            limits->put_TransactionTimeout(1000);
        }
        Bar bar;
        std::wstring known;
        ULONGLONG find_at = 0;
        int misses = 0;
        bool told = false;
        while (uia && !g_quit) {
            Sleep(100);
            std::wstring title;
            double seek_to, length;
            bool active, playing;
            {
                std::lock_guard<std::mutex> lk(g_mu);
                title = g_title;
                active = g_active;
                playing = g_playing;
                seek_to = g_seek_to;
                length = g_clock.length() > 0 ? g_clock.length() : g_clock.rough_length();
            }
            if (!active) {
                bar = {};
                known.clear();
                find_at = 0;
                misses = 0;
                continue;
            }
            if (title != known) { known = title; find_at = 0; misses = 0; }
            if (!bar.window) {
                if (GetTickCount64() < find_at) continue;
                const bool ok = find_bar(uia.Get(), title, bar);
                find_at = GetTickCount64() + (++misses < 4 ? 2000 : 15000);
                if (!ok) {
                    if (misses == 4 && !told && g_log) {
                        told = true;
                        g_log("telegram: its player bar can't be read, so there is no song position or seeking "
                              "(update Telegram Desktop, and keep its window open or minimized)");
                    }
                    continue;
                }
                if (g_log) g_log("telegram: reading the song position from its player bar");
                told = false;
                misses = 0;
            }
            if (seek_to >= 0 && length > 0) {
                const bool ok = click(bar, seek_to / length);
                if (!ok && g_log) g_log("telegram: couldn't move its slider");
                Sleep(120);   // let it land before the next look
                std::lock_guard<std::mutex> lk(g_mu);
                if (g_seek_to == seek_to) g_seek_to = -1;
            }
            HRESULT hr = S_OK, vr = S_OK;
            const int shown = telegram_time(name_of(bar.time.Get(), &hr));
            BSTR b = nullptr;
            vr = bar.value->get_CurrentValue(&b);
            const int percent = SUCCEEDED(vr) && b ? telegram_percent(std::wstring(b, SysStringLen(b))) : -1;
            SysFreeString(b);
            std::lock_guard<std::mutex> lk(g_mu);
            if (FAILED(hr) || FAILED(vr) || !IsWindow(bar.window)) {   // the bar was closed, or Telegram was
                bar = {};
                g_found = false;
                find_at = 0;
                continue;
            }
            if (g_title != title || !g_active) continue;
            g_found = true;
            if (shown >= 0) g_clock.observe(now_s(), shown, percent, playing);
        }
    }
    if (com) CoUninitialize();
}

} // namespace

void telegram_ui_track(LogFn log, const std::wstring& title, bool playing)
{
    {
        std::lock_guard<std::mutex> lk(g_mu);
        if (title != g_title || !g_active) {
            g_title = title;
            g_clock.reset();
            g_seek_to = -1;
        }
        g_active = true;
        g_playing = playing;
    }
    if (g_thread.joinable()) return;
    g_log = log;
    g_quit = false;
    g_thread = std::thread(work);
}

void telegram_ui_idle()
{
    std::lock_guard<std::mutex> lk(g_mu);
    g_active = g_found = false;
    g_seek_to = -1;
    g_clock.reset();
}

void telegram_ui_stop()
{
    telegram_ui_idle();
    g_quit = true;
    if (g_thread.joinable()) g_thread.join();
}

TelegramTime telegram_ui_time()
{
    std::lock_guard<std::mutex> lk(g_mu);
    TelegramTime t;
    t.found = g_found && g_clock.started();
    if (!t.found) return t;
    t.pos_s = g_seek_to >= 0 ? g_seek_to : g_clock.position(now_s());
    t.len_s = g_clock.length();
    return t;
}

bool telegram_ui_seek(double to_s)
{
    std::lock_guard<std::mutex> lk(g_mu);
    if (!g_found || g_clock.rough_length() <= 0) return false;
    g_seek_to = std::max(0.0, to_s);
    return true;
}

} // namespace fm
