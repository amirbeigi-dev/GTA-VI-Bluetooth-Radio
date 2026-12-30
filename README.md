# GTA VI Bluetooth Radio

Play your phone's music and Telegram Desktop's music on the car radio in GTA VI.

This is a fork of **[GTA6 Custom Radio](https://github.com/kunaiss/GTA-6-Custom-Radio-Station)** by [kunaiss](https://github.com/kunaiss). The original mod adds your own stations to the game's radio wheel. This fork adds a **Bluetooth** station and a **Telegram** station.

**[Download the installer (0.8.0-alpha.1)](https://github.com/amirbeigi-dev/GTA-VI-Bluetooth-Radio/releases/download/bt-v0.8.0-alpha.1/Bluetooth-Radio-Setup-0.8.0-alpha.1.exe)** · [All releases](https://github.com/amirbeigi-dev/GTA-VI-Bluetooth-Radio/releases) · [Changelog](bluetooth/CHANGELOG.md) · [Report a problem](https://github.com/amirbeigi-dev/GTA-VI-Bluetooth-Radio/issues/new?template=bluetooth.yml)

> This is an alpha version. Controlling the phone's music from the game doesn't work reliably. See [Known problems](#known-problems).

## What this fork adds

| | Original mod (v2.0.4) | This fork |
| --- | --- | --- |
| Local files, YouTube, Spotify, Plex and the other sources | Yes | Yes, unchanged |
| **Bluetooth station:** your phone's sound on the car radio | No | Yes |
| **Telegram station:** music from Telegram Desktop on the car radio | No | Yes |
| **Controller Mapping:** choose what a single tap, double tap and hold do on each button | No | Yes |
| Installer | `.cmd` script | One `.exe` that can also undo the installation |

The fork replaces the original plugin, so don't install both.

## What you need

- Windows 10 (2004 or newer) or Windows 11, 64-bit
- GTA VI 1.0.2.1, played offline through VODKA or WingVIn
- For the Bluetooth station: a PC with Bluetooth and a phone paired with it
- For the Telegram station: an up-to-date [Telegram Desktop](https://desktop.telegram.org/)

The mod runs on the VISE loader. On VODKA, the installer downloads it if you don't have it. On WingVIn, install [ReVISE](https://github.com/j5bak928-a11y/ReVise), an unofficial VISE port, yourself.

## Install on VODKA

1. Close the game and VODKA, including VODKA's icon next to the Windows clock.
2. Run the [installer](https://github.com/amirbeigi-dev/GTA-VI-Bluetooth-Radio/releases/download/bt-v0.8.0-alpha.1/Bluetooth-Radio-Setup-0.8.0-alpha.1.exe) and select your `vodka.exe`. The file isn't signed, so Windows may show a warning.
3. In VODKA, open **Mods → VISE → Plugins** and turn on **Bluetooth-Radio.asi**.
4. Start the game.

## Install on WingVIn

1. Update WingVIn, then close it.
2. Download the ZIP of [ReVISE](https://github.com/j5bak928-a11y/ReVise/releases/latest) (0.2.5 or newer), unpack it and run **Install ReVISE.bat**.
3. Run the [installer](https://github.com/amirbeigi-dev/GTA-VI-Bluetooth-Radio/releases/download/bt-v0.8.0-alpha.1/Bluetooth-Radio-Setup-0.8.0-alpha.1.exe) and select your `WingVIn.exe`.
4. On WingVIn's **Mods** page, keep **ReVISE** on and turn the built-in **Spotify Radio** off. Then press Play.

## Update or uninstall

**Update:** leave the plugin turned on, close the launcher and run the new installer. Your settings are kept.

**Uninstall:** run the same installer again. It offers to restore what you had before.

## Play music from your phone

1. Pair the phone with the PC in Windows Bluetooth settings. You only do this once.
2. Start the game, play a song on the phone and choose the PC as the phone's audio output.
3. Get in a car and select **Bluetooth** on the radio wheel.

Change and pause songs on the phone itself. If more than one phone is paired, right-click the **Bluetooth Radio** icon next to the Windows clock and pick yours.

## Play music from Telegram

1. Play a song in any chat in Telegram Desktop.
2. Get in a car and select **Telegram** on the radio wheel. The station appears by itself when Telegram Desktop is installed.

The wheel shows the song, artist, cover and progress bar. You can play, pause, skip and seek from the game. Next and previous follow the music in that chat.

- Keep Telegram's window open or minimized. The progress bar and seeking are read from it.
- The song length appears a few seconds after the song starts and can be off by a few seconds.
- Telegram's calls and notification sounds also play through the car radio while the station is on.
- To remove the station, turn off **Custom Radio Settings → Sources → Telegram** and restart the game.

## Controls

With the radio wheel open, double-tap **R2** for the next song and **L2** for the previous one. Hold them to seek. This works on stations that support it, such as Telegram and Spotify.

To change the buttons, open **Pause → Custom Radio Settings → Controls → Controller Mapping**.

## Known problems

- **The game can't reliably control the phone's music.** Next, previous and pausing when you leave the car didn't work on the iPhone we tested. Windows gives apps no public way to send these commands over the Bluetooth audio connection. The **Phone controls** menu next to the Windows clock is an experiment that may do nothing on your phone.
- **Music may keep playing after you leave the car.** Pause it yourself if it does.
- **The PC doesn't reconnect to the phone by itself.** If the sound stops, choose the PC on the phone again.

For more help with Bluetooth, see [Quick start and troubleshooting](bluetooth/QUICKSTART.md). For everything that comes from the original mod, such as Spotify, YouTube, local files and all settings, see the [original guide](UPSTREAM.md) and the [settings list](SETTINGS.md).

## Credits

This fork exists because of the people who made the original mod:

| | |
| --- | --- |
| [kunaiss](https://github.com/kunaiss) | Creator of [GTA6 Custom Radio](https://github.com/kunaiss/GTA-6-Custom-Radio-Station), the mod this fork is based on |
| [mastersword64](https://github.com/mastersword64) | Creator of [GTA6-FM](https://github.com/mastersword64/GTA6-FM), the PS5 mod that GTA6 Custom Radio is built on |
| [letilav0](https://github.com/letilav0) | Creator of [VISE](https://github.com/letilav0/VISE), the loader the mod runs on |
| [Switchbladd](https://github.com/Switchbladd), [gcardoso93](https://github.com/gcardoso93), [JaredWogan](https://github.com/JaredWogan), [Mbappinho](https://github.com/Mbappinho) | Contributors to GTA6 Custom Radio. See [what each of them made](UPSTREAM.md#contributors) |
| [amirbeigi-dev](https://github.com/amirbeigi-dev) | This fork: the Bluetooth and Telegram stations, Controller Mapping and the installer |

[AudioPlaybackConnector2](https://github.com/N0ahTM/AudioPlaybackConnector2) by N0ahTM helped with finding the phone's audio connection.

If you like the mod, give the [original project](https://github.com/kunaiss/GTA-6-Custom-Radio-Station) a star. Report problems with this fork [here](https://github.com/amirbeigi-dev/GTA-VI-Bluetooth-Radio/issues), not there.

## License

[GPL-3.0-or-later](LICENSE), the same as the original mod. To build it or contribute, see [Contributing](bluetooth/CONTRIBUTING.md).

This is an unofficial fan project. It isn't connected to Rockstar Games, Take-Two Interactive or Telegram, and it doesn't include the game or any music.
