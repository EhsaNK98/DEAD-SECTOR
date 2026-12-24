# DEAD-SECTOR

DEAD-SECTOR is an original, offline, single-player Android extraction-survival game project. The repository now contains an early Unity 6 / Universal Render Pipeline vertical-slice source tree.

## Verified status

- Repository and technology audit completed: [docs/PROJECT_AUDIT.md](docs/PROJECT_AUDIT.md).
- Unity project metadata, a bootstrap scene, and 17 C# runtime/editor scripts are present.
- `python3 tools/validate_project.py` passes. This checks project structure, Unity meta references, delimiter balance, and the absence of selected online API references.
- A local Tree-sitter C# parse reported no syntax errors. This is not a Unity compilation.
- **No Unity player build, APK, installation test, offline device test, FPS measurement, or real-device performance result has been completed.**

The source includes an original procedural ruined sector, isometric camera, touch/keyboard movement, manual shooting and reloading, weapon switching, infected AI states, searchable normal and secure containers, grid inventory with stacking/sorting/splitting, timed extraction, hideout crafting, weapon unlocks, procedural audio, graphics settings, and versioned local saves with checksums and backups. These are source implementations awaiting Unity compilation and device verification; they are not a claim that the full game specification is finished.

## Project structure

- `Assets/Scripts/` — runtime gameplay, persistence, procedural world, audio, and interface code.
- `Assets/Editor/` — URP setup and Android build entry points.
- `Assets/Scenes/Main.unity` — bootstrap scene; the world is generated at runtime.
- `Assets/Settings/` — generated URP settings location.
- `Packages/` — Unity package manifest.
- `ProjectSettings/` — Unity 6 and Android player settings.
- `docs/` — audit, architecture, roadmap, and testing documentation.
- `.github/workflows/` — source validation and opt-in Android build workflows.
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

The checked-in player settings target Android API 34, support API 24 and later, use IL2CPP, and request Vulkan with OpenGL ES fallback. Signing is not configured in the repository. A local unsigned/debug build must not be represented as a release-signed production build.

## CI Android build

The **Android build** workflow is manually dispatched and requires Unity credentials to be configured as GitHub Actions secrets:

- Personal license: `UNITY_LICENSE` (and the account values required by the selected GameCI version), or
- Professional license: `UNITY_EMAIL`, `UNITY_PASSWORD`, and optionally `UNITY_SERIAL`.

Configure secrets in the GitHub repository UI; do not paste credential values into chat or commit them. Optional Android signing secrets use the GameCI names documented in `.github/workflows/android.yml`. Then run **Actions > Android build > Run workflow** for the current branch.

A successful workflow uploads an artifact named `DEAD-SECTOR-Android-APK`. Download and inspect the actual APK before providing a download link. The workflow does not install or test the APK on a device.

## Offline and originality requirements

The game must not require internet access, accounts, servers, multiplayer, or cloud saves. All player-facing text must be English. Do not copy assets, maps, characters, branding, source code, or other protected content from STLK or any other game.

See [the architecture notes](docs/ARCHITECTURE.md), [testing status](docs/TESTING.md), and [development roadmap](docs/DEVELOPMENT_ROADMAP.md) for details and remaining work.
