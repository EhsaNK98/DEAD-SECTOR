# DEAD-SECTOR — Testing Status

Test date: 2026-12-24

## Completed checks

- Repository audit and clean-branch inspection.
- `python3 tools/validate_project.py`: passed. This is a structural source check, not a Unity build.
- Local Tree-sitter C# parse over all runtime/editor scripts: no syntax errors reported. This is not semantic compilation against Unity assemblies.
- Source review for selected online API references: no matches in runtime scripts.

## Not completed

- Unity Editor import, package resolution, C# semantic compilation, and URP asset validation.
- Unity EditMode and PlayMode tests.
- Android APK generation or APK signature inspection.
- Installation and launch on a POCO X6 Pro or any other Android device.
- Wi-Fi-disabled and mobile-data-disabled launch/play tests.
- Movement, combat, AI, loot, inventory, extraction, hideout, crafting, and save/load device tests.
- FPS, frame pacing, memory, temperature, battery, 30-minute, and 60-minute measurements.

## Required next checks

1. Open the project in Unity `6000.0.23f1`, resolve packages, and inspect the Console for compile errors.
2. Run Play Mode and verify the bootstrap scene, procedural world, camera, and main menu.
3. Add and run Unity Test Framework tests for inventory transactions, save recovery, raid commit rules, and AI state transitions.
4. Build an Android APK and inspect its signature and contents.
5. Install on the primary device and execute the functional/offline test matrix.
6. Profile before optimizing; record actual device, OS, graphics preset, frame rate, memory, thermals, and battery results.

No checkbox in this document should be interpreted as a passed device or performance test until evidence is attached.
