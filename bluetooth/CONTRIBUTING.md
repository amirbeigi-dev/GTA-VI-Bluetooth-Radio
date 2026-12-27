# Contributing

Base work on the fork's main branch. Use a topic branch, add a regression test and submit a PR to the fork. Keep user audio off disk and remove device identifiers from reports. Preserve upstream attribution and the GPL-3.0-or-later license.

Run python3 bluetooth/tests/check.py with GCC on Linux. On Windows run `powershell.exe -NoProfile -MTA -File bluetooth/receiver/Start.ps1 -Mode SelfTest` before testing Bluetooth. The CI workflow builds against a pinned VISE checkout and runs upstream playback and menu checks. Hardware gates are tracked separately.

The root VERSION is the upstream engine version. Bump bluetooth/VERSION, the receiver report and bluetooth/CHANGELOG.md together. Run the workflow on main with the prerelease box selected, or push a matching bt-vX.Y.Z-alpha.N tag on the tested commit to request a GitHub prerelease. The tag pipeline verifies SHA256SUMS.txt and the Windows package. Stable promotion is manual after all hardware gates.

A main-branch commit titled exactly `release(bluetooth): bt-vX.Y.Z-alpha.N` also requests a prerelease. Keep the version aligned and let the tests finish before moving main.
