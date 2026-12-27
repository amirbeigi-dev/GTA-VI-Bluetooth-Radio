# Reads and moves a stand-in for Telegram Desktop's player bar, made with the same toolkit (Qt 6). Needs Qt.
cmake_minimum_required(VERSION 3.24)
project(TelegramUiTest LANGUAGES CXX)
set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
find_package(Qt6 REQUIRED COMPONENTS Widgets)
add_executable(Telegram WIN32 player.cpp)   # the mod looks for Telegram.exe
target_link_libraries(Telegram PRIVATE Qt6::Widgets)
add_executable(telegram_ui_test ui_test.cpp ../../src/telegram_ui.cpp)
target_compile_definitions(telegram_ui_test PRIVATE NOMINMAX UNICODE _UNICODE)
target_link_libraries(telegram_ui_test PRIVATE ole32 oleaut32 user32)
