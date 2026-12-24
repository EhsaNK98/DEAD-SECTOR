# DEAD-SECTOR

DEAD-SECTOR is an original, offline, single-player Android extraction-survival game project. The repository contains an early Unity 6 / Universal Render Pipeline vertical-slice source tree and a CI-built Android development APK.

## Verified status

- Repository and technology audit completed: [docs/PROJECT_AUDIT.md](docs/PROJECT_AUDIT.md).
- Unity project metadata, a bootstrap scene, and 17 C# runtime/editor scripts are present.
- `python3 tools/validate_project.py` passes. This checks project structure, Unity meta references, delimiter balance, and selected offline boundaries.
- A local Tree-sitter C# parse reported no syntax errors. This is not a substitute for Unity Editor testing.
- GitHub Actions Unity build run `51652092057` completed successfully in 13m9s and produced `DEAD-SECTOR-Android-APK`.
- The APK passed ZIP archive integrity and `apksigner verify --verbose` checks in CI before publication.
- The APK is published as a GitHub release asset; see [the development report](docs/DEVELOPMENT_REPORT.md) for its exact size, checksum, build commit, and installation instructions.
- **No APK installation/launch test, offline device test, gameplay test, FPS measurement, thermal test, or battery test has been completed.** The project is still a vertical slice, not a claim that the full game specification is finished.

The source includes an original procedural ruined sector, isometric camera, touch/keyboard movement, manual shooting and reloading, weapon switching, infected AI states, searchable normal and secure containers, grid inventory with stacking/sorting/splitting, timed extraction, hideout crafting, weapon unlocks, procedural audio, graphics settings, and versioned local saves with checksums and backups. These implementations have now been compiled by the CI Unity Android build, but their runtime behavior remains unverified on a device.

## Android development APK

- Filename: `DEAD-SECTOR.apk`
- Size: 40,562,923 bytes (40.56 MB / 38.68 MiB)
- SHA-256: `12dac3588e461a61485b218f9e320ea0996f01f551972725c04304baeef254d1`
- Direct download: https://github.com/EhsaNK98/DEAD-SECTOR/releases/download/android-vertical-slice/DEAD-SECTOR.apk
- Release page: https://github.com/EhsaNK98/DEAD-SECTOR/releases/tag/android-vertical-slice

The published APK was built from CI commit `be1c878ced21df966da0a95a8ea3efd9c9046563`. Subsequent commits changed CI publishing and documentation only; they did not change runtime game scripts. GitHub's release API confirms that the asset is uploaded. This sandbox could not follow GitHub's storage-CDN redirect to download the bytes locally, so a local download comparison and device installation remain unperformed.

## Project structure

- `Assets/Scripts/` — runtime gameplay, persistence, procedural world, audio, and interface code.
- `Assets/Editor/` — URP setup and Android build entry points.
- `Assets/Scenes/Main.unity` — bootstrap scene; the world is generated at runtime.
- `Assets/Settings/` — generated URP settings location.
- `Packages/` — Unity package manifest.
- `ProjectSettings/` — Unity 6 and Android player settings.
- `docs/` — audit, architecture, roadmap, development report, and testing documentation.
- `.github/workflows/` — source validation, Android build, and APK publication workflows.
- `tools/validate_project.py` — license-free structural validation.

## Development requirements

- Unity `6000.0.23f1` with Android Build Support.
- Android SDK/NDK components requested by that Unity editor.
- A valid Unity license for editor and CI builds.
- For device testing: `adb` and a compatible Android device or emulator.

Open the repository root in Unity and allow package resolution. The editor setup creates the URP assets under `Assets/Settings/`. Review the scene and player settings before building.

## Local Android build

1. Open `Assets/Scenes/Main.unity` and enter Play Mode to check the procedural bootstrap.
2. In Unity, choose **DEAD-SECTOR > Build Android APK**.
3. Confirm that `build/Android/DEAD-SECTOR.apk` is produced and that the build log reports success.
4. Install the APK with `adb install -r build/Android/DEAD-SECTOR.apk` or copy it to an Android device.
5. Test launch, touch controls, saving, and offline play on the device. A successful build alone is not a device-test result.

The checked-in player settings target Android API 34, support API 24 and later, use IL2CPP, and request Vulkan with OpenGL ES fallback. The CI APK passed signature verification, but its certificate identity and production-release signing configuration have not been audited. Do not describe it as a production-signed release build.

## CI Android build and APK publication

The **Android build** workflow runs on relevant branch pushes and can also be manually dispatched. It requires Unity credentials to be configured as GitHub Actions secrets:

- Personal license: `UNITY_LICENSE`, together with the account values required by the selected GameCI version; or
- Professional/account license: `UNITY_EMAIL`, `UNITY_PASSWORD`, and optionally `UNITY_SERIAL`.

Configure secrets in the GitHub repository UI; do not paste credential values into chat or commit them. Optional Android signing secrets use the GameCI names documented in `.github/workflows/android.yml`.

A successful build uploads an artifact named `DEAD-SECTOR-Android-APK`. The **Publish Android APK** workflow can download that artifact from a specified build run, verify the APK archive and Android signature, and upload it to the GitHub release. The workflow does not install or test the APK on a device.

## Offline and originality requirements

The game must not require internet access, accounts, servers, multiplayer, or cloud saves. All player-facing text must be English. Do not copy assets, maps, characters, branding, source code, or other protected content from STLK or any other game.

See [the architecture notes](docs/ARCHITECTURE.md), [testing status](docs/TESTING.md), [development report](docs/DEVELOPMENT_REPORT.md), and [development roadmap](docs/DEVELOPMENT_ROADMAP.md) for details and remaining work.
