# DEAD-SECTOR — Development Roadmap

## Phase 1 — Audit and foundation

- [x] Inspect repository, remotes, branch, and existing files.
- [x] Review high-level STLK gameplay reference without copying protected content.
- [x] Record technology, tooling, licensing, and testing constraints.
- [x] Initialize Unity 6 / URP project structure and English-only application shell.
- [ ] Establish procedural isometric world, camera, touch input, and player movement.
- [x] Add a compilable Android build path and automated source checks.

## Phase 2 — Playable vertical slice

- [ ] Implement manual shooting, reload, weapon switching, health, and damage feedback.
- [ ] Implement efficient patrol, detection, investigation, chase, attack, search, and return AI states.
- [ ] Add searchable containers, randomized loot, grid inventory, and equipment slots.
- [ ] Add extraction points, timed extraction, enemy pressure, and persistent raid outcomes.
- [ ] Add hideout preparation, crafting, local progression, and transactional save/load with backups.
- [ ] Add original procedural audio and mobile-friendly interface polish.

## Phase 3 — Graphics and optimization

- [ ] Add graphics presets and individual quality controls.
- [ ] Profile before optimization; record draw calls, memory, frame time, and loading costs.
- [ ] Apply measured improvements such as pooling, batching, LOD, culling, and texture compression where appropriate.
- [ ] Test 30- and 60-minute sessions on the POCO X6 Pro.

## Phase 4 — Content expansion

- [ ] Add original maps and distinct enemy populations.
- [ ] Expand weapons, attachments, ammunition, medical items, missions, and hideout upgrades.
- [ ] Review all player-facing text for professional English and consistent terminology.

## Phase 5 — QA and Android delivery

- [ ] Run Unity EditMode/PlayMode tests and automated build validation.
- [ ] Test launch, menus, movement, combat, AI, loot, inventory, extraction, hideout, crafting, and save/load.
- [ ] Test with Wi-Fi and mobile data disabled.
- [ ] Install and test on a real Android device; record actual device, Android version, FPS, memory, thermals, and battery results.
- [x] Build and signature-check a CI development APK; document its filename, size, checksum, and installation steps.
- [ ] Install and launch the APK on a real device and complete the functional/offline test matrix.
- [x] Publish an honest development report separating implemented features from remaining work.

## Source checkpoint — 2026-12-24

The initial vertical-slice source is present, including the bootstrap scene, procedural world, movement/combat scripts, enemy states, inventory, extraction, hideout, audio, UI, and local save system. CI run `51652092057` successfully compiled the Unity Android build and produced an APK; publication run `51654603310` verified its archive/signature and uploaded the release asset. Runtime testing, device validation, offline testing, and performance measurement remain incomplete. See [the development report](DEVELOPMENT_REPORT.md) for exact artifact details.

## Delivery status rule

No feature, test, build, device result, or download link will be marked complete without corresponding implementation or verification evidence.
