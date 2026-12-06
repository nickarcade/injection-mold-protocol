# Architecture Overview — Injection Mold Protocol

## 1. Clean-Room Separation

`Injection Mold Protocol` strictly separates **runtime engine code** (MIT-licensed, stored in `src/` and `tools/`) from **user-owned local game assets** (generated locally at runtime/install time under `UserData/InjectionMoldProtocol/`).

```text
User's Legally Owned Donor Game
        │
        ▼  (AssetRipper Premium — ShaderExportMode: 2)
Local ExportedProject/
        │
        ├─► tools/imp_extract.py ──► UserData/InjectionMoldProtocol/
        │                               ├── CustomCharacters/<Id>/{character.json, localization.json, charsel.png, sprites/}
        │                               ├── weapons.json (stats + auto-discovered VFX & material bindings)
        │                               ├── icons/, vfx/, audio/
        │                               └── imp_shaders_{pc,android}.bundle
        │
        └─► tools/shader_bundle/ (Unity 6000.0.62f1)
                └── BuildImpShaderBundle.cs ──► imp_shaders_pc.bundle / imp_shaders_android.bundle
```

## 2. Synthetic DLC Pack Pipeline (`DataAndUnlockPatches.cs`, `ModRegistryAndLocalization.cs`)

To categorize imported content cleanly alongside official Vampire Survivors DLCs without unlocking or altering any official DLC:

1. **Synthetic `DlcData` & `BundleManifestData`**: Registered inside `DataManager` under `ModConstants.PackDlcType = (DlcType)8` and `ModConstants.PackContentGroup = (ContentGroupType)12` with localized title `"Injection Mold Protocol"`.
2. **DlcSystem Integration**: `PackDlcPatches` appends **only** `ModConstants.PackDlcType` to `OwnedDlc`, `IncludedDlc`, and `GetDlcTypesToLoad`, and removes it from `GetMissingDlc`.
3. **UI Filters & Banishing**:
   - `CharacterSelectFilterPanel.PopulateFilters` sorts `PackContentGroup` into the DLC filter bar.
   - `CollectionsPage.Populate` groups pack weapons under `"Injection Mold Protocol"` when sorting by version.
   - `MegaSealPanel.Start` exposes the pack toggle so players can banish/unbanish the pack in-game.

## 3. Customello Character Pipeline (`ModContentCatalog.cs`, `ModRegistryAndLocalization.cs`)

- Scans `UserData/InjectionMoldProtocol/CustomCharacters/*` at startup.
- Strips incompatible keys (`placeholder`, `showcase`, `skins`, and internal `_*` metadata keys) prior to invoking `DataManager.RegisterWorkshopCharacter(CharacterType, JArray)`.
- Allocates deterministic workshop slots via `RuntimeCharacters.Workshop.Allocate(...)` and binds `ContentGroupType` to `ModConstants.PackContentGroup`.

## 4. Data-Driven Weapon Archetypes, Status Effects & Keyword Squad System (`WeaponArchetypePatches.cs`, `StatusEffectPatches.cs`, `SquadSystemPatches.cs`)

- **Weapon Archetypes & Status Effects**: All 12 weapon archetypes (`ExplosiveBolt`, `FlameStream`, `MeleeSweep`, `LaserBeam`, `ThermalBeam`, `SpreadShot`, `ChainLightning`, `OrbitWeapon`, `Boomerang`, `GroundZone`, `DropStrike`, `AreaPulse`, `AuraField`) and 18 status effects read VFX sprite filenames, icons, audio clips, and compiled shader material names dynamically from `WeaponDef` (`weapons.json`) and `StatusEffectDef` (`status_effects.json`), keeping the C# codebase completely free of hardcoded third-party asset names.
- **Keyword Squad System (`SquadSystemPatches.cs`)**:
  - Characters and weapons carry `FactionKeywords` and `Keywords` lists extracted locally from donor character JSONs, `weapons.json`, and `imp_weapon_params.json` (`tools/imp_extract.py` + `ImpParamCatalog`).
  - When a weapon is initialized (`Weapon.InitWeapon`), `ModContentCatalog.FindSquadFollowerForWeapon` enforces dual faction + keyword overlap checks against the player character (`AlwaysHidden` companions are skipped unless matching a weapon directly), then checks active living followers first to reuse an existing squadmate before recruiting a new one.
  - On a mismatch, `SquadSystemPatches` recruits a compatible Conga follower via Vampire Survivors' native `GameManager.AddFollower(..., AIType.Conga, false, 0, false)`, forces `IsFollower = true`, `PickupMode.IgnoreAll`, `PermanentInvulnerability = true`, visual setup (`ConfigureCharacterVisuals`), and `GetDamaged` damage cancellation.
  - The weapon remains owned by the player's `CharacterWeaponsManager` (preserving HUD slots, level-up pools, and chest evolutions), while `WeaponFollowerMap` routes projectile spawn origins, `ImpWeaponEngine` behaviors, `Weapon.Fire` custom effects, `GarlicWeapon` aura rigs, and nozzle/shield rigs to the assigned follower's world position.
  - Champions configured with `PowerPerFollower` / `SquadScaling` scale `PPower()` by active squad size (`ModRuntimeState.GetSquadCount`), and weapons with `SpawnFollowerLevels` recruit additional Conga followers on level-up.

## 4b. Generic Data-Driven Weapon Engine (`src/InjectionMoldProtocol/WeaponEngine/`)

Custom weapons whose `Behavior` or `Archetype` resolves to an `ImpBehaviorKind` bypass vanilla template firing cleanly via `Weapon.Fire(bool)` Prefix interception and execute inside a self-contained, zero-GC C# combat engine:

- **`ImpWeaponEngine.cs`**: Central behavior dispatcher (`IImpWeaponHandler`), damage/crit/status pipeline (`DealWeaponDamage` preserving native DPS attribution by `WeaponType`), `SquadSystemPatches` follower origin routing, shield damage absorption (`TryAbsorbOwnerDamage`), and clean `ResetScene()` lifecycle hooks.
- **`ImpSpatialGrid.cs`**: 50 ms refreshed 2D spatial hash grid (`QueryCircle`, `QueryCone`, `QueryCapsule`, `FindClosest`, `FindStrongest`, `FindRandomInCircle`, `FindDensestCluster`, `SumEnemyHpInRadius`) writing into caller-owned reusable buffers.
- **`ImpObjectPools.cs`**: Pooled `ImpProjectileActor`, `ImpLineActor`, and `ImpZoneActor` primitives with frame animation, trails, ground shadows, blend-mode switching, and per-instance shader material caching.
- **`ImpStatusEngine.cs`**: 12-type enemy status & player buff engine (`Burning` with `onDeath` callbacks, `Bleeding`, `Poisoned`, `Oiled` fire amplification, `Vulnerable`, `PanicScatter`, `Slowed`, `Disarmed`, `Stunned`, `Stasis`, `Blessed`, `Hastened`) reading VFX sprite keys from `status_effects.json`.
- **`Handlers/ImpArchetypeHandlers.cs`**: Generic implementations for 19 combat `ImpBehaviorKind` primitives calibrated to Vampire Survivors 100-PPU world coordinates and driven purely by `weapons.json` and `imp_weapon_params.json` (extracted locally from Unity `.prefab` YAML by `tools/imp_extract.py`).
- **`Handlers/ImpWeaponSelectorUI.cs`**: Interactive Unity uGUI modal draft overlay (`ScreenSpaceOverlay`, `sortingOrder=500`, `Il2CppTMPro` + fallback `Text`, touch/mouse/keyboard/gamepad) pausing `Time.timeScale` during selection and swapping selector items for drafted weapons.

## 5. Cross-Platform Audio & Shader Engine (`SoundPatches.cs`, `ModAssets.cs`)

### Shaders
- Automatically probes `imp_shaders_android.bundle` on Android or `imp_shaders_pc.bundle` on PC (with `imp_shaders.bundle` fallback).
- Loads compiled `Shader` and `Material` objects using `AssetBundle.LoadAllAssetsAsync(Il2CppType.Of<T>())` (avoiding `AssetBundle.GetAllAssetNames()`, which is stripped in IL2CPP builds of Vampire Survivors).

### Audio
1. **Priority 1 — Unity `AudioClip` AssetBundle (PC & Android)**: Loads `imp_audio_pc.bundle` / `imp_audio_android.bundle` / `imp_audio.bundle` via `LoadAllAssetsAsync(Il2CppType.Of<AudioClip>())` and plays through a 10-channel pooled `AudioSource` ring.
2. **Priority 2 — Android Loose `.ogg` Fallback**: When `OperatingSystem.IsAndroid()`, uses reflection over `UnityEngine.AndroidJNI` to initialize an Android `SoundPool` with a 24-clip LRU cache. Because `AndroidJNI` is invoked via reflection, `InjectionMoldProtocol.dll` has zero hard compile-time dependency on `UnityEngine.AndroidJNIModule.dll`.
3. **Priority 3 — Windows PC Loose `.wav` Fallback**: P/Invokes `winmm.dll` `PlaySoundW` (`SND_FILENAME | SND_ASYNC | SND_NODEFAULT`) for loose `.wav` clips when no audio AssetBundle is present.

## 6. Cross-Platform IL2CPP Harmony Safety Constraints

Because the same assembly targets both x64 PC (`MelonLoader`) and ARM64 Android (`LemonGX` / `libcoreclr`):
- Never patch IL2CPP methods that pass or return Unity value structs (`Vector2`, `Vector3`, `Nullable<T>`, `EggDouble`, `Il2CppSystem.Action`) by value.
- Never patch short native methods below ARM64 inline detour thresholds (e.g., `Weapon.OnWeaponAdded()`, `ContentGroupMethods.IsRuntimeCharacterGroup`).
- Avoid hooking `Shake` / `ProCamera2DShake` during `OnInitializeMelon`.
