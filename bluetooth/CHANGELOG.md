# 0.8.0-alpha.1 • WingVIn

- Run on WingVIn through ReVISE, an unofficial VISE port. The setup accepts WingVIn.exe, checks for ReVISE and installs into its user-plugins folder.
- Start the Bluetooth receiver on WingVIn. It only started under vodka.exe before, so the Bluetooth station stayed silent.
- VODKA installations keep the same files and update as before.

# 0.7.0-alpha.1 • Telegram Desktop station

- Add a Telegram station to the radio wheel when Telegram Desktop is installed. Next, previous, play, pause and song info use Windows media controls. Its sound is captured and played through the game like Spotify's.
- Show Telegram's song position and seek by reading and clicking the player bar in its window. The mouse and window focus stay untouched.
- Ignore seeking on other players that report no song length. It skipped to the next song before.
- The station played correctly in the game with Telegram Desktop. Controlling the phone's music from the game did not work on the tested iPhone and stays experimental.
- New README and credits.

# 0.6.4-alpha.1 • iPhone remote

- Run the media remote independently of phone audio. Before, it stopped as soon as audio dropped, so an iPhone could never pair while it was available. Keep it on in later sessions until turned off.
- While the remote is on, let the iPhone open the control link. Accept a single paired subscriber. Several subscribers control nothing.
- Stop waiting for a media service query after 20 seconds and discard late replies. Show the remote state in the tray and the control report.
- iPhone hardware validation pending.

# 0.6.3-alpha.1 • Automatic phone controls

- Hold a Bluetooth LE session to the one paired phone that is playing, so track changes and exit pause no longer depend on a manual query that Windows abandons after a few seconds. Resume waiting after a dropped link. Try three times when the phone is reachable but its media service is not listed yet.
- Applies only while the phone's audio is open. No A2DP request, pairing or advertising. Stop media remote also releases the link.
- Build the installer for pull requests. iPhone hardware validation pending.

# 0.6.2-alpha.1 • Independent media keys and iPhone discovery

- Activate verified media key subscriptions while the single Apple service query is still running. Stop waiting after 20 seconds, discard late replies and keep listening passively during setup.
- Hand off to AMS only after the service is ready. Maintain a single command reader. No automatic reconnect.
- Show the current discovery stage, elapsed time and selected subscriber status. Flag saved bindings that disagree with a unique audio match. Require explicit selection for conflicts.
- Hardware validation pending.

# 0.6.1-alpha.1 • Phone controls and exit pause

- Keep the remote active during one explicit, uncached Apple service query. Match saved BLE identities, Windows device containers or a unique name. Check incoming paired subscribers independently of the client connection state.
- Seed playback state for music already playing. A new playback notification wins over a stale read. With only media keys, issue a discrete Pause once on leaving a live station and require manual resume.
- Update open tray controls, hide conflicting connection commands and add a copyable report without device or track identifiers. No audio reconnect. Physical iPhone validation pending.

# 0.6.0-alpha.1 • Bluetooth media remote

- Opt in to encrypted BLE Consumer Control keys or a separate Apple media invitation on Windows adapters with peripheral support.
- Send each manual button to one paired subscriber. Use the phone state for automatic pause and resume. Do not infer playback from a button press.
- Preserve existing client modes, A2DP, controller mapping and rollback. Hardware validation pending.

# 0.5.1-alpha.1 • iPhone control discovery

- Start device access from the Windows tray thread to support consent prompts.
- Add Find iPhone once for paired devices. Scan only on request, check identity and query AMS directly. Retain full discovery as a separate manual option.
- Distinguish unreachable devices, missing AMS and subscription errors. Leave incoming audio and the no-reconnect policy unchanged. iPhone hardware validation pending.

# 0.5.0-alpha.1 • Phone playback controls

- Detect a late incoming BLE connection and allow one manual discovery. Expose test commands and connection status in the tray. Never request an audio reconnect.
- Use reported playback state for manual play and pause. Handle AMS toggle-only players and isolate individual command failures.
- Send seek offsets from the game to MCS players. Apple AMS jumps depend on the app. Audio-only links still have no remote control.
- Test the Windows command channel, transport packets, new installs, upgrades and rollback.

# 0.4.0-alpha.1 • Bluetooth auto-pause

- Add a live toggle to Controls. Use explicit Pause and Play only with reported playback state and supported commands. Ignore short gaps and cancel on manual controls, track changes or session loss.
- Ship a single installer for clean setups and upgrades from 0.2.x and 0.3.x with a separate rollback receipt.

# 0.3.0-alpha.1 • Incoming Bluetooth and controller mapping

Apply Bluetooth-Radio-Update-0.3.0-alpha.1.exe to an existing 0.2.x installation with VODKA closed. Select vodka.exe. Run again to undo before using any prior uninstaller. This patch has its own release number, separate from the base installer.

- Enable one incoming A2DP sink. Never call OpenAsync, request reconnection or reset the sink for silence. Choose the PC from the paired phone. Devices that require the PC to initiate may remain disconnected.
- Show connection state and device name on the Bluetooth wheel. Query a media service only on an already connected paired BLE device.
- Add Controller Mapping to Controls. Choose a button, set Single tap, Double tap and Hold and tune timing and trigger threshold. Show separate double-tap icons and mark unavailable actions.
- Smooth transitions to and from driver-signaled silence over up to two milliseconds. Listening tests on the target hardware are pending.

# 0.2.0-alpha.1 • Automatic Bluetooth Radio

Choose **Bluetooth-Radio-Setup-0.2.0-alpha.1.exe**. Close VODKA, the game and the old receiver. Select vodka.exe. Enable **Mods → VISE → Plugins → Bluetooth-Radio.asi** and launch normally. Run Setup again to restore the prior install.

- A game-scoped Windows receiver replaces the manual live launcher. Automatic reconnect, device selection, pause for speaker handoff, and diagnostics are available in the system tray.
- Audio uses event-driven WASAPI with fallback, MMCSS scheduling, a 400 ms prefill and 10 ms game feed reads. Short lock conflicts retry without submitting a block of silence. Extra buffering can increase initial delay.
- Phone media commands and track data use Apple AMS or generic MCS when exposed by a paired device. Windows may supply an exact-match local thumbnail. The Bluetooth logo is the fallback.
- The existing Custom Radio plugin is replaced, with verified copies and a restore option. Existing VISE and prior manager receipts are preserved. An absent loader requires internet for a pinned VISE download.
- The installer and helper are unsigned. Windows hardware testing is still required for actual dropout frequency, reconnection, artwork and control support. The separate Probe ZIP is optional.

# 0.1.0-alpha.2 • Audio comparison

Use **Bluetooth-Probe-0.1.0-alpha.2.zip** and run **Compare-Audio.cmd** with the game closed. Start at low volume. A is the direct Windows path for 10 seconds, followed by 4 seconds of muted playback. B uses a separate buffered output on the same endpoint for 15 seconds. Rate the result after B. The passages are consecutive. No audio is recorded to disk.

- Increased the requested capture buffer from 100 to 250 ms and reduced session queries in the capture loop.
- Added a short stereo ramp at abrupt, flagged forward position gaps in both the preview and live receiver. Continuous audio is unchanged by this step.
- Report driver flags separately from timestamp errors, position gaps, full-scale samples and preview queue starvation. Keep the original isolation test available.
- The game package still uses the native station and its own output queue. Do not run the preview and live receiver together.

A clean comparison, phone support and game compatibility still require hardware checks. A buffer cannot repair distortion already present in the source.

# 0.1.0-alpha.1 • First hardware evaluation

- New native Bluetooth station source based on Custom Radio v2.0.4.
- Windows A2DP discovery and a temporary session-level isolation test with a local diagnostic report.
- Local shared memory transport, bounded stereo buffer and independent cursors.
- Optional Apple AMS and Bluetooth LE MCS command helper.
- Linux transport tests and a Windows build, test and prerelease pipeline.

This is an experimental build. Actual Bluetooth isolation, phone commands and in-game behavior need hardware validation. No automatic reconnection or phone track metadata yet. Use the standalone probe first.
