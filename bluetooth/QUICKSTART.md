# GTA VI Bluetooth Radio • Windows x64 alpha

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

## After a Windows plugin build is available

**Only a CI package with plugins/gta6-custom-radio.asi contains the game mod.** The standalone diagnostic ZIP does not install a mod. Use a separate offline test profile with a working VISE loader and game build 1.0.2.1. Back up existing Custom Radio files. Do not run two copies of the plugin or use the upstream installer to fetch this fork. With the game closed, merge the CI package's plugins directory beside your runner executable. Keep existing unrelated files. Check game_sound=1 and separate_stations=1 in radio.ini. Restart after changes.

Run **Start-Radio.cmd**, repeat the signal check and keep it open. Select Bluetooth in the radio wheel. Switch to another station and turn the radio off to check that the phone isn't audible twice. Press Q in the receiver when done. A lost connection can require restarting the receiver. Restore your backed-up Custom Radio files to uninstall.

**Phone-Controls.cmd** is optional. Select the same paired phone from the BLE list. P/S/N/B request play/pause/next/previous. Q closes the control helper. Supported players may also accept these requests through the radio controls in the modified plugin. A successful GATT write alone does not prove playback changed. Unsupported devices retain normal phone-side controls. Control traffic stays on Bluetooth. The radio cannot filter notifications that the phone mixes into its media stream.
