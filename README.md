# GTA VI Bluetooth Radio

**[0.7.0-alpha.1 Windows setup](https://github.com/amirbeigi-dev/GTA-VI-Bluetooth-Radio/releases/tag/bt-v0.7.0-alpha.1)** · One unsigned installer for a new setup or an upgrade from 0.2.x through 0.6.4. Keep the existing plugin enabled before closing VODKA. Run again to undo.

[![Build and test](https://github.com/amirbeigi-dev/GTA-VI-Bluetooth-Radio/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/amirbeigi-dev/GTA-VI-Bluetooth-Radio/actions/workflows/build.yml)
[راهنمای فارسی](bluetooth/README.fa.md) · [Report a Bluetooth problem](https://github.com/amirbeigi-dev/GTA-VI-Bluetooth-Radio/issues/new?template=bluetooth.yml)

Experimental Windows x64 fork of [GTA6 Custom Radio v2.0.4](https://github.com/kunaiss/GTA-6-Custom-Radio-Station/tree/v2.0.4). Stream a paired phone to an in-game car radio over Bluetooth. No phone app or Wi-Fi transport required.

**0.7.0-alpha.1** • Windows x64 • VODKA / VISE • offline game build 1.0.2.1. Experimental. The first version played on an iPhone setup in game. Hardware validation of this update is still needed.

## Control playback on the phone

**Controls now connect on their own.** While the phone plays through the PC, the receiver asks Windows to hold a Bluetooth LE link to that same paired phone and opens its media service as soon as the phone is reachable. **Phone controls** in the tray shows **Waiting for phone link**, then **AMS** (iPhone) or **MCS**. Unlock the phone near the PC the first time. After a dropped link it waits again. It never opens or reconnects audio. This needs exactly one matching phone under **Select paired BLE phone**. Close Microsoft Phone Link if it is connected to the same phone. Most Android phones offer neither service, so use the remote below.

**iPhone: pair the PC as a remote.** iOS looks for remote controls while it pairs, so an existing audio pairing is not enough.

1. Forget the PC in iPhone **Settings → Bluetooth** and remove the iPhone in Windows Bluetooth settings.
2. Start the game so the receiver runs. Right-click **Bluetooth Radio** in the Windows tray and choose **Turn on iPhone remote**.
3. On the iPhone open **Settings → Bluetooth**, tap the PC's name and accept the code on both devices. The tray shows **Remote on | Phone connected**.
4. Play music with the PC as output. If the PC is not offered for audio, add the iPhone in Windows Bluetooth settings.

The remote stays on in later sessions so the iPhone can reconnect. **Turn off iPhone remote** stops it. While it is on, the PC is visible over Bluetooth LE and does not open a control link itself. With remote keys alone, leaving the car sends Pause and you press Play yourself. If the Apple service also answers, playback can resume automatically.

- **Media keys** — with the iPhone remote connected and audio playing, try **Toggle** and **Next** under **Phone controls**. With Bluetooth auto-pause enabled, leaving a live station sends a discrete Pause once. Use Play manually to return without playback feedback. Fast-forward and rewind use short holds. The player determines how far to move.
- **Keys + AMS** — Apple service commands with media keys for additional actions. Automatic resume requires playback feedback. A sent key alone does not confirm playback.
- **Invite iPhone (AMS only)** — alternative for phones which do not subscribe to media keys. Advertise a local service and query the paired phone once.
- **No BLE peripheral role** — these two modes need a capability unavailable on this adapter. Existing audio and client modes remain available.

The following client modes are still available.


**iPhone showing BLE Unreachable** — Keep music playing, unlock the paired iPhone and open Settings → Bluetooth. Right-click Bluetooth Radio in the Windows tray, then choose **Phone controls → Find iPhone once**. This scans for up to 10 seconds if the BLE link is offline, checks the paired identity and requests only the Apple Media Service. If a matching advertisement is missing it uses the selected Windows pairing. Check the menu again after discovery. Verify Pause and Next on the phone. This does not change A2DP or enable automatic reconnect.

- **iPhone BLE not seen** means no matching live device was found and the service request was unreachable.
- **iPhone link failed** means Windows saw a link or matching device but could not reach the service.
- **No Apple service** means the targeted query returned no AMS service. **Connect controls once** is an alternative for a full discovery.
- **AMS link failed** indicates a failure opening the service. The next menu line gives more detail.


While streaming, open **Bluetooth Radio → Phone controls** in the Windows tray. If the phone connects to BLE a few seconds late the receiver can now see it. For **BLE offline**, use **Connect controls once**. For **Select BLE phone**, pick the matching phone under **Select paired BLE phone**. This sends one discovery request to that device. No automatic reconnect. If the phone is missing, it needs a Windows BLE pairing. Audio pairing alone does not guarantee a control service.

Test **Pause** and **Next** in this menu. Watch the phone to confirm the change. Sent means the write succeeded. A player may still refuse it. **No AMS or MCS** means the client mode could not find a control service. Try the iPhone remote. Unavailable commands are disabled. For supported players, double-tap R2 or L2 in the radio wheel to skip tracks. Hold to seek. Apple AMS supports app-defined jumps where advertised. MCS can use the configured number of seconds with Move Relative or writable Track Position.

## Install or upgrade

1. Pair the phone with Windows. Close VODKA (including its tray icon), the game and any earlier receiver.
2. In [Releases](https://github.com/amirbeigi-dev/GTA-VI-Bluetooth-Radio/releases) choose **Bluetooth-Radio-Setup-0.7.0-alpha.1.exe**. Pick **vodka.exe** once. Setup keeps existing VISE or fetches and checks the pinned 0.9.10 bundle if missing. It refuses ambiguous loader installations.
3. Open **Mods → VISE → Plugins → Bluetooth-Radio.asi**. Enable it and play. Changes take effect next launch. Select the Bluetooth station in the car. If the phone asks where to play, choose this PC. No CMD or background service is needed.

The fork replaces the earlier Custom Radio ASI. Its switch controls the whole fork. Keep only one copy. Reopen Setup to restore the previous installation. See [Quick start and troubleshooting](bluetooth/QUICKSTART.md) and [Changelog](bluetooth/CHANGELOG.md).

## Live status and playback

**Custom Radio Settings → Controls → Bluetooth auto-pause** defaults to On. Leaving the vehicle, tuning away or pausing the game requests Pause. Coming back to the station requests Play only after the player confirmed the automatic pause. Manual controls, a track change, disabling the option or a lost session cancel pending resume. Calls and focus follow your radio settings. Requires an already connected AMS or MCS player with playback status and supported commands. Audio only cannot control the phone.

Select this PC from the paired phone. When multiple sources are paired, select which one to listen for in the tray. This version enables an incoming Windows audio sink. It sends no A2DP Open or reconnect requests, including after silence or a disconnect. Windows or the phone can still decide to reconnect. On systems where the phone cannot initiate A2DP, the station will stay disconnected.

The car wheel shows the connected phone or Not connected. In **Custom Radio Settings → Controls → Controller Mapping**, select a button, then assign Single tap, Double tap and Hold. On digital buttons all three Off keeps the existing shortcuts. Disabled explicitly overrides a shortcut. Use a different button from the game wheel opener. The wheel mapping does not suppress game controls. For R2 and L2 the default double tap changes tracks and holding seeks. Press twice within 320 ms and release. Adjust hold time, tap window and trigger pressure on the same page. N/A means the action is unavailable on that source.

| Indicator | Meaning |
| --- | --- |
| Live | Capture is delivering frames without the driver silence flag |
| Waiting for audio | Connected but no new non-silent packets |
| Select PC on phone | Listening for the phone to open audio |
| Audio only | No usable paired Bluetooth LE media service detected |
| AMS / MCS | Apple or generic Bluetooth media service connected |

Default keys are **Pause**, **End** and **Home**. The game shows supported actions. Local pause silences the station when remote pause is unavailable. Title, artist, duration, progress, repeat and skip depend on the phone and player. Paired BLE devices with a different name can be linked from the tray. A matching Windows session may provide a cover. Otherwise the station uses its own logo. No online artwork lookup.

## Telegram Desktop station

If Telegram Desktop is installed, a **Telegram** station appears on the radio wheel. Play a song in any Telegram chat on the PC, then select the station in the car. It uses Windows media controls, like the Spotify station: next / previous song, play / pause, pause on leaving the car, song title, artist and cover, and the sound comes from the car.

- Start the song in Telegram first. The mod does not open Telegram or choose a chat. Next and previous follow that chat's music.
- Seeking and the progress bar come from Telegram's own player bar, because Telegram Desktop gives Windows no song position. Keep its window open or minimized, and Telegram up to date. The song length appears some seconds into a song and is accurate to a few seconds.
- Telegram's calls, voice messages and notification sounds go through the game too while the station plays.
- To remove it, turn off **Custom Radio Settings → Sources → Telegram** (`telegram=0` in `radio.ini`). Its station leaves the wheel the next time the game starts.

Hardware validation pending.

### How it works

The VISE plugin starts a companion for the lifetime of the runner. It listens for incoming A2DP, identifies a unique phone session, temporarily mutes that direct route and captures 48 kHz stereo using WASAPI. The worker requests MMCSS audio scheduling and packet notifications with a polling fallback. The game reads 10 ms blocks from a one-second ring with 400 ms initial buffering. A busy lock delays the read instead of injecting silence. The native station has another queue. Buffer sizes are not end-to-end latency measurements. Diagnostics contain counters and status, no recorded audio. Bluetooth dropouts before capture can still be audible.

### Verification

Run **python3 bluetooth/tests/check.py** on Linux and **powershell.exe -NoProfile -MTA -File bluetooth/receiver/Start.ps1 -Mode SelfTest** on Windows. GitHub Actions builds the plugin and checks the upstream test suite before packaging. The hardware probe requires a paired device.

### Credits

GPL-3.0-or-later. See the [original project credits](UPSTREAM.md#contributors) and [upstream reference](UPSTREAM.md). Endpoint discovery was informed by [AudioPlaybackConnector2](https://github.com/N0ahTM/AudioPlaybackConnector2), implemented here independently in C#. Apple controls follow the [Apple Media Service specification](https://developer.apple.com/library/archive/documentation/CoreBluetooth/Reference/AppleMediaService_Reference/Specification/Specification.html). This project does not distribute the game or a music library.
