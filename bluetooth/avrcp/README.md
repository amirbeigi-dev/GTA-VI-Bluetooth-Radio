# Bluetooth Classic control experiment

This branch exercises the radio's commands with an AVRCP controller and a simulated player on Windows. The distributed Windows installer is unchanged. The experiment has no connection to the laptop's physical Bluetooth radio or to an iPhone.

## What the test covers

The [Windows workflow](../../.github/workflows/avrcp.yml) builds the mod's native event emitter and the existing C# auto-pause logic. A Python reader maps the named events to Google Bumble AVRCP commands over a virtual BR/EDR link. A second virtual device accepts commands and reports playback state.

- Every accepted press must receive a release. Next and Previous change the simulated track.
- Toggle reads the target's playback status. Unknown states and rejected requests must not cause retries.
- The C# fixture receives the virtual player's reported status and a synthetic vehicle timeline. It checks automatic pause and resume and preserves a pre-existing manual pause.
- Fast forward and rewind send short key holds. The test does not assert a specific number of seconds or a working phone timeline.

The test has no live Bluetooth audio, physical radio, game process, phone or media app. The CI fixture uses the same local event names as the receiver. Do not run it alongside an active receiver.

## Windows transport constraint

Windows lists [AVCTP and AVRCP](https://learn.microsoft.com/windows-hardware/drivers/bluetooth/general-bluetooth-support-in-windows). Its [AudioPlaybackConnection API](https://learn.microsoft.com/uwp/api/windows.media.audio.audioplaybackconnection) manages audio reception. It exposes no AVRCP pass-through command method. [Bluetooth Winsock](https://learn.microsoft.com/windows/win32/bluetooth/bluetooth-and-socket) documents RFCOMM. The [AVRCP specification](https://www.bluetooth.com/specifications/specs/a-v-remote-control-profile-1-6-3/) uses AVCTP over L2CAP. Successful socket creation alone can be misleading, as shown in [CPython issue 148449](https://github.com/python/cpython/issues/148449).

A Windows [L2CAP profile driver](https://learn.microsoft.com/windows-hardware/drivers/bluetooth/creating-a-l2cap-client-connection-to-a-remote-device) would need to coexist with the system AVCTP channel, meet driver signing requirements and pass real hardware tests. That coexistence is unverified. [Bumble on Windows](https://google.github.io/bumble/platforms/windows.html) normally expects direct access to an HCI device through WinUSB. Replacing the internal adapter's Windows driver could interrupt the very audio path this mod uses. The test does not change any drivers, request pairing or reconnect any device.

## Hardware acceptance criteria

Keep the existing Windows audio sink on the built-in adapter. Confirm the target is the selected phone, then verify Pause, Play, Next and Previous by observing the phone itself. Check manual pause, switching devices and no automatic reconnect. A virtual test or a controller acknowledgment cannot satisfy these criteria.
