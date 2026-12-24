# DEAD-SECTOR — Development Report

Date: 2026-12-24  
Branch: `arena/180f561e-dead-sector`  
Base commit: `b977d67319ec1b3b8183eecb87f317c16f9175e5`  
Published APK build commit: `be1c878ced21df966da0a95a8ea3efd9c9046563`

## Scope and honest status

DEAD-SECTOR is an original, offline, single-player isometric extraction-survival vertical slice built with Unity 6, URP, and C#. The source now has a successful remote Unity Android build and a published, signature-checked development APK. It is **not yet a complete game**, and no device installation, gameplay, offline, or performance test has been completed.

The published APK was built from the commit above. Later commits changed CI publishing and documentation only; they did not change runtime game scripts.

## Deliverables

### Source

- Repository: https://github.com/EhsaNK98/DEAD-SECTOR
- Branch: `arena/180f561e-dead-sector`
- Unity project root: repository root
- Bootstrap scene: `Assets/Scenes/Main.unity`
- Structural validator: `python3 tools/validate_project.py`

### Android development APK

| Field | Value |
| --- | --- |
| Filename | `DEAD-SECTOR.apk` |
| Size | 40,562,923 bytes (40.56 MB / 38.68 MiB) |
| SHA-256 | `12dac3588e461a61485b218f9e320ea0996f01f551972725c04304baeef254d1` |
| Direct download | https://github.com/EhsaNK98/DEAD-SECTOR/releases/download/android-vertical-slice/DEAD-SECTOR.apk |
| Release page | https://github.com/EhsaNK98/DEAD-SECTOR/releases/tag/android-vertical-slice |
| GitHub asset ID | `936415393` |

GitHub's release API reports the asset as uploaded. The APK passed ZIP integrity and `apksigner verify --verbose` checks in CI before upload. This sandbox could not follow GitHub's storage-CDN redirect to download and compare the bytes locally. The APK is a CI-built development artifact; its certificate identity and production-release signing configuration have not been audited.

## Verification evidence

| Check | Result |
| --- | --- |
| Structural source validator | Passed |
| Local Tree-sitter C# syntax parse | Passed; not Unity semantic compilation |
| GitHub Actions Android build `51652092057` | Succeeded in 13m9s |
| APK archive integrity | Passed in CI |
| APK signature verification | Passed in CI with `apksigner verify --verbose` |
| APK publication run `51654603310` | Succeeded |
| Release asset upload | Confirmed by GitHub release API |
| Direct download from this sandbox | Blocked by storage-CDN network policy |
| Device installation/launch | Not tested |
| Offline device play | Not tested |
| FPS/frame pacing/memory/thermal/battery | Not measured |

## Implemented in the vertical-slice source

These are source implementations compiled by the CI build, not claims of device-tested gameplay:

- Procedural ruined-sector geometry, original primitive-based characters, isometric camera, and touch/keyboard input.
- Manual shooting, pellets/spread, reloading, reserve ammunition, weapon switching, health, stamina, and damage feedback.
- Infected enemy types with patrol, detection, investigation, chase, attack, search, and death states.
- Searchable normal and secure containers with randomized loot.
- Grid inventory with stacking, placement checks, sorting, splitting, carried loot, secure storage, and overflow storage.
- Timed extraction with enemy alert pressure, raid death/loss handling, and persistent raid outcomes.
- Hideout crafting, weapon unlocks, local progression counters, graphics presets, and procedural audio.
- Versioned local JSON saves with SHA-256 payload checksums, temporary writes, backups, and recovery paths.
- English-only immediate-mode UI and offline-only runtime code.

## Remaining work

1. Install the APK on a POCO X6 Pro or another Android device and record launch, UI, input, and gameplay results.
2. Test movement, combat, AI, looting, inventory transactions, extraction, hideout, crafting, progression, and save/recovery on device.
3. Test launch and play with Wi-Fi and mobile data disabled.
4. Add Unity EditMode/PlayMode tests and inspect runtime behavior in the Unity Editor.
5. Audit the APK signing certificate and establish a stable production update key.
6. Expand the single procedural slice into the requested multiple maps, equipment/attachment systems, broader content, missions, and hideout upgrades.
7. Profile before optimizing and measure the requested frame-rate, memory, thermal, battery, and long-session targets on hardware.

The full feature specification remains a multi-phase development plan. No FPS target, device test, offline test, or production-release claim is made without corresponding evidence.
