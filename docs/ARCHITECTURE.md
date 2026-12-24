# DEAD-SECTOR — Architecture Notes

## Engine and rendering

- Unity `6000.0.23f1`, C#, Android player target.
- URP package `17.0.3`; `Assets/Editor/ProjectSetup.cs` creates and assigns the pipeline and renderer assets when the editor loads or the Android build entry point runs.
- The main scene contains a single runtime bootstrap object. `GameRuntime` creates the world, player, enemy manager, camera, audio, and interface at startup.
- The first world uses deterministic, project-owned primitive geometry and materials. It does not depend on downloaded models, textures, audio, or map data.
- Android settings request API 34, minimum API 24, IL2CPP, Vulkan and OpenGL ES, and disable analytics submission.

## Runtime flow

`GameRuntime` owns the current `GameMode` and `SaveData`. It coordinates these components:

- `ProceduralWorld`: original map geometry, containers, extraction points, and enemy spawn positions.
- `PlayerController`: movement, camera-relative input, shooting, reload, weapon switching, health, and healing.
- `EnemyManager` and `EnemyAI`: bounded enemy population, patrol/investigate/chase/attack/search states, noise response, line-of-sight checks, and damage.
- `GameUI`: responsive immediate-mode touch interface, virtual stick, aiming, HUD, inventory, hideout, settings, and result screens.
- `AudioManager`: short original procedural clips and independent master/music/effects volume controls.
- `GraphicsController`: quality presets and bounded resolution/frame-rate settings.

## Inventory and persistence

`InventoryData` stores grid entries with position and dimensions. Additions are transactional: a failed add restores a snapshot. Removal, sorting, and splitting preserve item counts when space is available.

`SaveSystem` writes JSON under `Application.persistentDataPath` using:

1. A versioned envelope and SHA-256 checksum.
2. A temporary file followed by replacement of the primary save.
3. A backup copy and post-write checksum verification.
4. Backup recovery when the primary file is invalid.

`RaidSave` persists carried and secure inventories, raid time, player state, weapon state, kills, and searched container IDs. A new raid moves a defined loadout from the stash into the raid inventory. Successful extraction stores carried and secure items; death stores only secure items and loses carried items. Overflow storage is used when the main stash is full. No network API is used by these systems.

## Offline boundary

The runtime scripts contain no web request, HTTP client, socket, account, analytics, or cloud-save integration. Unity package resolution and CI builds are development-time network activities, not game runtime dependencies.

## Known vertical-slice limitations

- The world and characters are original procedural primitives, not final production art or animation sets.
- AI uses simple steering and line-of-sight checks rather than a baked navigation mesh.
- Inventory interaction currently supports inspection, use, sorting, and splitting; full drag/drop equipment and attachment interfaces are not implemented.
- Only one original sector layout is present.
- Dynamic resolution, ambient occlusion, advanced post-processing, ASTC pipeline validation, and profiler-driven optimization remain to be implemented and measured.
- No Unity compilation, Android installation, offline device test, or performance test has been performed in the audit sandbox.
