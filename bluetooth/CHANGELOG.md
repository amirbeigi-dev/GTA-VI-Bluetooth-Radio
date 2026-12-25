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
