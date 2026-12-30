#pragma once
#include <cwctype>
#include <string>
#include <string_view>

// Where this plugin runs, from the paths of the game's executable and of the plugin's folder.
namespace fm {

inline std::wstring runner_path(std::wstring_view path) {
    if (path.starts_with(L"\\\\?\\")) path.remove_prefix(4);
    std::wstring out(path);
    for (auto& c : out) c = c == L'/' ? L'\\' : wchar_t(std::towlower(wint_t(c)));
    while (out.ends_with(L'\\')) out.pop_back();
    return out;
}

// VODKA: vodka.exe with VISE's plugins folder beside it.
inline bool vodka_runner(std::wstring_view exe, std::wstring_view plugins) {
    const auto file = runner_path(exe);
    const auto slash = file.find_last_of(L'\\');
    return slash != std::wstring::npos && file.substr(slash) == L"\\vodka.exe" &&
           runner_path(plugins) == file.substr(0, slash) + L"\\plugins";
}

// WingVIn: ReVISE loads the player's own plugins from its data folder.
inline bool wingvin_runner(std::wstring_view plugins) {
    return runner_path(plugins).ends_with(L"\\mods\\.pengvin\\data\\vise\\user-plugins");
}

// The Bluetooth receiver starts only from a normal installation.
inline bool receiver_runner(std::wstring_view exe, std::wstring_view plugins) {
    return vodka_runner(exe, plugins) || wingvin_runner(plugins);
}

}  // namespace fm
