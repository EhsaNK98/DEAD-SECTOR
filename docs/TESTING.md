# DEAD-SECTOR — Testing Status

Test date: 2026-12-24

## Completed checks

- Repository audit and clean-branch inspection.
- `python3 tools/validate_project.py`: passed. This is a structural source check, not a Unity build.
- Local Tree-sitter C# parse over all runtime/editor scripts: no syntax errors reported. This is not semantic compilation against Unity assemblies.
- Source review for selected online API references: no matches in runtime scripts.
- GitHub Actions Android build run `51652092057`: succeeded in 13m9s on commit `be1c878ced21df966da0a95a8ea3efd9c9046563`; Unity produced and uploaded `DEAD-SECTOR-Android-APK`.
- APK publication run `51654881283`: succeeded with the final cleaned workflow after downloading the existing artifact in CI.
- CI APK checks: ZIP integrity passed and `apksigner verify --verbose` passed before the release upload.
- GitHub release API confirms `DEAD-SECTOR.apk` is uploaded, size 40,562,923 bytes, with SHA-256 digest `12dac3588e461a61485b218f9e320ea0996f01f551972725c04304baeef254d1`.

The sandbox could not follow GitHub's storage-CDN redirect to compare a locally downloaded copy. This does not negate the CI archive/signature result, but it is not a local download or installation test.

## Not completed

- Local Unity Editor import and independent inspection of the generated URP assets. The remote CI build did perform Unity import/package resolution and compilation.
- Unity EditMode and PlayMode tests.
- APK installation and launch on a POCO X6 Pro or any other Android device.
- Wi-Fi-disabled and mobile-data-disabled launch/play tests.
- Movement, combat, AI, loot, inventory, extraction, hideout, crafting, and save/load device tests.
- Production signing-certificate audit and update-compatibility testing.
- FPS, frame pacing, memory, temperature, battery, 30-minute, and 60-minute measurements.

## Required next checks

1. Install the published APK on the primary device and record the actual device, Android version, and launch result.
2. Run Play Mode/device checks for the bootstrap scene, procedural world, camera, main menu, touch controls, and all gameplay loops.
3. Add and run Unity Test Framework tests for inventory transactions, save recovery, raid commit rules, and AI state transitions.
4. Execute the functional and offline test matrix with Wi-Fi and mobile data disabled.
5. Audit the APK signing certificate and establish a stable update key before production distribution.
6. Profile before optimizing; record actual device, OS, graphics preset, frame rate, memory, thermals, and battery results.

No checkbox in this document should be interpreted as a passed device or performance test until evidence is attached.
