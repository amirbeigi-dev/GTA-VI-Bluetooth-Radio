# GTA VI Bluetooth Radio • Windows x64 alpha

## Control playback on the phone

**Controls connect on their own** when exactly one paired phone matches the audio source. The tray shows **Waiting for phone link**, then **AMS** or **MCS**. Unlock the phone near the PC the first time and close Microsoft Phone Link if it uses the same phone.

**If it keeps waiting, try the media remote.** Keep audio playing from the phone. In the Windows tray open **Bluetooth Radio → Phone controls → Start media remote**. Open Bluetooth settings on the phone and select your PC if necessary. Verify pairing on both devices. Keep your existing audio pairing. The PC advertises a BLE Consumer Control service while enabled. It requests the Apple Media Service once for a unique paired match while advertising. If unavailable it still listens for incoming media key subscriptions during the 60-second setup window. The tray updates as the link changes. Media keys can activate immediately during the 20-second Apple service check. A late result is discarded. If **Saved phone differs** appears, check the paired list. **[Audio match]** indicates a unique Windows container or name match. Confirm only your own phone. For a missing match use **Select paired BLE phone** and select only your phone. If controls stay disabled use **Copy control report** once the in-progress label clears. It excludes device identifiers and track information. Use **Stop media remote** to stop advertising. The remote is opt-in per session. The PC must support BLE peripheral mode. No extra driver, Wi-Fi, phone app, keyboard or mouse configuration is required.

- **Media keys** — try **Toggle** and **Next** in the tray. With Bluetooth auto-pause enabled, leaving a live station sends a discrete Pause once. Use Play manually to return without playback feedback. Fast-forward and rewind use short holds. The player determines how far to move.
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

Test **Pause** and **Next** in this menu. Watch the phone to confirm the change. Sent means the write succeeded. A player may still refuse it. **No AMS or MCS** means the client mode could not find a control service. Try the media remote. Unavailable commands are disabled. For supported players, double-tap R2 or L2 in the radio wheel to skip tracks. Hold to seek. Apple AMS supports app-defined jumps where advertised. MCS can use the configured number of seconds with Move Relative or writable Track Position.

## Install or update

For 0.2.x through 0.6.2 keep the plugin enabled before closing VODKA. Use the same installer to undo the update before using an older uninstaller.

Close the game, VODKA and any old receiver. Run **Bluetooth-Radio-Setup-0.6.3-alpha.1.exe**, select **vodka.exe** and confirm. Requires a local drive, Windows 10 2004 or newer, .NET Framework 4.8 and a compatible paired phone. The installer is unsigned. Compare the download to SHA256SUMS.txt. No PowerShell script is required for regular playback.

Use **VODKA → Mods → VISE → Plugins → Bluetooth-Radio.asi**. Native mods is a separate list. Turn on VISE and the plugin for the next launch. Keep the data directory named **plugins/gta6-custom-radio**. Existing radio.ini is preserved and needs game_sound=1 and separate_stations=1. Do not install both ASIs.

Play audio on the phone, choose the PC as its output and select Bluetooth on the vehicle wheel. Quit the game to close the receiver. If more than one source is paired, use the tray icon to select one. The receiver waits for the phone to open A2DP. Select the PC on your phone after switching away. Automatic reconnect and playback watchdogs are removed. Native Windows and phone behavior are independent.

Open Custom Radio Settings → Controls → Controller Mapping. Select a button before editing its gestures. Use the vehicle wheel to view double-tap hints. Unavailable phone commands are marked N/A.

**Phone controls (paired BLE)** lets you explicitly select the same phone if its Bluetooth LE name differs. Only bind your own phone. A2DP alone carries audio. With AMS or MCS, transport commands and metadata depend on the player. A matching local Windows media session must expose a thumbnail with the same title and artist for cover display. No desktop app is controlled via global media keys.

## Backups

Run the same installer again and select the same runner to roll back. The installer keeps copies and a manifest under **.bt-radio/bluetooth-v2** beside vodka.exe. The older manager receipt stays in place. Roll back this update before using that manager to undo the original installation. Shared VISE files and locally edited new data may be retained. No game saves are touched. A power interruption may leave a stage folder with originals under **.bt-radio**. Keep it for recovery.

## Investigate a dropout

Use the tray menu **Open diagnostics** to view **radio.log** under %LOCALAPPDATA%/GTAVIBluetoothRadio. It logs the longest interval between capture packets since connection, including pauses, and cumulative silent frames. Compare with VODKA's plugin log at the same time. A large interval during steady playback can indicate capture starvation. If it stays small, check game-side refill counters. No single counter diagnoses a radio fault. For the optional tests below, use the separate Probe ZIP while the game is closed.

## First test (no game needed)

1. Extract this folder to a writable location. Pair your phone in Windows Bluetooth settings. Keep the phone and PC volume moderate. Close other A2DP receiver utilities.
2. Run **Test-Bluetooth.cmd**. Select your phone if prompted. Play a continuous, clearly audible track on the phone. Select the PC as its Bluetooth output.
3. When you hear it, press Enter. It should play for 3 seconds, then go quiet for 4 seconds. Answer Y only if the direct music actually stopped during the quiet interval. Do not pause the track or change volume.
4. Look for **PASS**. Share only Bluetooth-Diagnostic.json and whether you heard an echo. The connection opened by the probe closes when it exits, so output may switch back to the phone.

No admin rights, phone app, registry changes, virtual cable or game install required. Windows 10 2004+ or 11, Windows PowerShell 5.1, .NET Framework and a compatible Bluetooth adapter are required. Microphone privacy settings may restrict capture. The CMD launcher uses a process-only execution policy for the included scripts. Inspect them before running. No permanent policy change.

The probe reads only the selected phone's endpoint and temporarily mutes its matching Windows playback session. It never mutes the PC master output. Q stops capture. Let it exit normally. Force-closing the window may leave the phone's A2DP SNK entry muted. If necessary, restore that entry in Volume Mixer and reconnect. The report holds counters, stage, OS build and error codes, with no PCM, phone name or device ID.

| Result | Meaning |
| --- | --- |
| NO_ENDPOINT / AMBIGUOUS | No unique session-to-phone match. No mute attempted. |
| ALREADY_MUTED | Unmute the phone output first. |
| NO_BASELINE | No usable audio before the mute. Check output selection and keep music playing. |
| NO_MUTED_PCM | The signal stopped after muting. The isolation strategy needs review. |
| CHECK_ROUTING | The PCM check alone did not establish silence. |
| RESTORE_REQUIRED | Check Volume Mixer and restore the phone entry manually. |
| ERROR | Include stage and HRESULT from the JSON report. |

## Comparing crackle after a successful probe

Close the game and other receivers. Use low volume and continuous playback for at least 30 seconds. Start **Compare-Audio.cmd** and press Enter once the phone is audible. Listen to A (10 s direct), the quiet interval (4 s) and B (15 s buffered on the same output). The direct sound resumes briefly. Select 1 for noise only in A, 2 for B only, 3 for both, 4 for neither or 5 if unsure or missing audio. This updates Bluetooth-Diagnostic.json. Do not run both launchers together.

Only the Windows preview uses the extra output buffer, targeting 160 ms where available. The preview does not run in the game. Incoming packet analysis and edge smoothing also run in Live mode. A flagged packet alone never causes a fade. Forward gaps compare device positions to the preceding packet end, excluding bad timestamps. These are driver reports and cannot prove an audible defect. OutputDrops counts frames, OutputStarves counts empty queue observations after playback starts. A missing preview is inconclusive.
