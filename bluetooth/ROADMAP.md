# Milestones and acceptance

| Milestone | Automated work | Owner test and approval |
| --- | --- | --- |
| 0.1 alpha • receiver | Bind the selected A2DP endpoint, check 48 kHz PCM, temporary session mute, restore and redacted report. | Gate A. With the game closed run Test-Bluetooth.cmd once. PASS plus audible confirmation of the quiet interval. |
| 0.2 alpha • native station | Build x64, run ABI and menu tests, package the station. Verify a live receiver and native playback together. | Gate B. Verify Bluetooth on wheel, single audio, off and station switch, enter/exit car, pause/resume, no conflict with existing hotkeys. Confirm runner and VISE versions. |
| 0.3 beta • controls | Exercise AMS and MCS when advertised. Validate supported actions, reconnect, metadata and disconnect behavior. | Gate C. Confirm the actual phone changes track, including while locked. Test both mobile platforms before claiming compatibility with both. |
| 1.0 stable | Implement remaining fixes and automatic reconnect, review release artifacts, document compatibility, rollback and performance. | Gate D. Approve a 30-minute drive, reconnection, relaunch and clean removal before marking stable. |

Do not advance a hardware gate on the strength of a simulated test. A failed isolation check blocks general distribution. If the muted input disappears, inspect the endpoint/session routing before considering a separate virtual device. No change to the system default output is part of this alpha.
