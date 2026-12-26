# GTA VI Bluetooth Radio

[![Build and test](https://github.com/amirbeigi-dev/GTA-VI-Bluetooth-Radio/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/amirbeigi-dev/GTA-VI-Bluetooth-Radio/actions/workflows/build.yml)
[راهنمای فارسی](bluetooth/README.fa.md) · [Report a Bluetooth problem](https://github.com/amirbeigi-dev/GTA-VI-Bluetooth-Radio/issues/new?template=bluetooth.yml)

Experimental Windows x64 fork of [GTA6 Custom Radio v2.0.4](https://github.com/kunaiss/GTA-6-Custom-Radio-Station/tree/v2.0.4). Stream a paired phone to an in-game car radio over Bluetooth. No phone app or Wi-Fi transport required.

**0.1.0-alpha.2** adds a buffered listening test. Native audio targets GTA VI 1.0.2.1 with a compatible VISE host. iPhone and Android are targets, with hardware validation pending.

[Bluetooth prereleases](https://github.com/amirbeigi-dev/GTA-VI-Bluetooth-Radio/releases) · [Quick start](bluetooth/QUICKSTART.md) · [Milestones](bluetooth/ROADMAP.md) · [Changelog](bluetooth/CHANGELOG.md) · [Development](bluetooth/CONTRIBUTING.md)

Run **bluetooth/Test-Bluetooth.cmd** before installing anything in the game. Only use a Windows build of this fork for the in-game phase. The original project's downloads and installer do not include Bluetooth.

## VODKA setup and recovery

[Download the Windows manager](https://github.com/amirbeigi-dev/GTA-VI-Bluetooth-Radio/releases/tag/setup-v0.1.0-alpha.2) · [Backup and restore guide](bluetooth/setup/README.md)

After a successful probe, close the game and launcher. Extract the manager outside the runner folder. Open **Radio-Manager.cmd** and select **vodka.exe**. It checks for VISE, verifies any pre-existing Custom Radio backup before replacement and can toggle or restore the radio. Choose **1** separately for a copy of a known save directory. The Native mods switch does not control VISE.

## Which download do I need?

Open **[Releases](https://github.com/amirbeigi-dev/GTA-VI-Bluetooth-Radio/releases)** and expand Assets. The two source archives are for development.

| Package | When to use it | Entry point |
| --- | --- | --- |
| `Bluetooth-Probe-*.zip` | First run, with the game closed | `Test-Bluetooth.cmd` |
| `GTA-VI-Bluetooth-Radio-*.zip` | After the probe passes, with a working offline VISE setup | [Back up and install the plugin](bluetooth/QUICKSTART.md#after-a-windows-plugin-build-is-available), then run `Start-Radio.cmd` |
| `SHA256SUMS.txt` | Check the ZIP you downloaded | Compare its hash with `Get-FileHash <zip-file>` in PowerShell |

Use a paired phone and a compatible Windows Bluetooth adapter. There is no USB, Wi-Fi or cloud audio relay. The phone may mix notification sounds into the same stream. Leave the receiver running while driving. Stop with **Q**.

After a successful probe, use **Compare-Audio.cmd** to investigate crackle outside the game. Compare direct playback with buffered playback on the same Windows endpoint. [Listening test and diagnostics](bluetooth/QUICKSTART.md#comparing-crackle-after-a-successful-probe).

### Playback controls

The phone remains the player. Optionally start `Phone-Controls.cmd` to test Bluetooth LE commands on a supported device. A phone can stream audio even when it exposes no usable remote service.

| Action | Control helper | Default radio key |
| --- | --- | --- |
| Play or pause | P or S | Pause |
| Next track | N | End |
| Previous track | B | Home |

### How it works

Windows AudioPlaybackConnection opens the paired A2DP source. The helper verifies endpoint identity through Core Audio device topology, asks WASAPI for 48 kHz signed stereo, and temporarily silences only the matching playback session. Endpoint discovery relies on an observed Windows session identifier convention and can fail closed. The helper checks for actual PCM after muting before enabling the live bridge.

A per-user local memory mapping contains one second of signed 16-bit stereo. The game worker starts 100 ms behind the newest frame, resynchronizes after 300 ms of lag and rejects stale writes. The native radio engine adds its own buffering. Those settings are not end-to-end latency measurements. The optional BLE remote handles explicit transport buttons separately. Streaming only runs while the helper is open. No audio is written to disk by this bridge.

### Verification

Run **python3 bluetooth/tests/check.py** on Linux and **powershell.exe -NoProfile -MTA -File bluetooth/receiver/Start.ps1 -Mode SelfTest** on Windows. GitHub Actions builds the plugin and checks the upstream test suite before packaging. The hardware probe requires a paired device.

### Credits

GPL-3.0-or-later. See the [original project credits](UPSTREAM.md#contributors) and [upstream reference](UPSTREAM.md). Endpoint discovery was informed by [AudioPlaybackConnector2](https://github.com/N0ahTM/AudioPlaybackConnector2), implemented here independently in C#. Apple controls follow the [Apple Media Service specification](https://developer.apple.com/library/archive/documentation/CoreBluetooth/Reference/AppleMediaService_Reference/Specification/Specification.html). This project does not distribute the game or a music library.
