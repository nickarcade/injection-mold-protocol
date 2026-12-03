# Injection Mold Protocol

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Platform: PC + Android](https://img.shields.io/badge/Platform-Windows%20PC%20%7C%20Android-brightgreen.svg)](#supported-platforms)
[![Mod Loader: MelonLoader / LemonGX](https://img.shields.io/badge/Loader-MelonLoader%20%7C%20LemonGX-orange.svg)](#requirements)
[![Clean-Room Code Only](https://img.shields.io/badge/Assets-Zero%20Redistributed%20IP-informational.svg)](#legal--ownership-notice)

**Injection Mold Protocol** is a clean-room, cross-platform **Vampire Survivors** DLC-framework mod (built in C# / IL2CPP) that registers a synthetic DLC pack category (`Injection Mold Protocol`) across Character Select, Collection (`Sort by Version`), and Banish/Seal menus, loads Customello-format character packages, and drives 12 data-driven weapon archetypes with compiled Unity shaders and cross-platform audio.

> **Why the name?** Following Vampire Survivors' punny DLC naming tradition, *Injection Mold Protocol* nods to plastic-sprue tabletop miniatures while keeping the repository 100% free of third-party trademarks and copyrighted content.

---

## Legal & Ownership Notice

- **You MUST legally own both _Vampire Survivors_ and the donor title** whose assets you choose to import locally.
- **Zero copyrighted or trademarked assets are included in this repository.** There are no `.png` sprites, `.ogg`/`.wav` audio clips, `.shader`/`.shadergraph` files, `.bundle` AssetBundles, game `.dll` binaries, or copyrighted character/weapon names or lore descriptions in this repository or its git history.
- All game assets, localized names/descriptions, and shaders are extracted **locally on your own machine** from your own legally purchased installation using the clean-room scripts in [`tools/`](tools/).
- This project is an independent, unofficial community mod and is not affiliated with or endorsed by poncle or any third-party IP holder.
- Free official Vampire Survivors DLCs are **not** unlocked or modified by this mod.

---

## Supported Platforms

One compiled assembly (`InjectionMoldProtocol.dll`) runs across **all PC storefronts and Android**:

| Platform / Storefront | Required Mod Loader | Default Game Directory | Audio & Shader Support |
| --- | --- | --- | --- |
| **PC — Steam** | [MelonLoader](https://melonwiki.xyz/) (IL2CPP, `v0.6.x+`) | `C:\Program Files (x86)\Steam\steamapps\common\Vampire Survivors` | `imp_shaders_pc.bundle` + `imp_audio_pc.bundle` (or loose `.wav` fallback) |
| **PC — Xbox for PC / Microsoft Store** | [MelonLoader](https://melonwiki.xyz/) (IL2CPP, `v0.6.x+`) | `C:\XboxGames\Vampire Survivors\Content` | `imp_shaders_pc.bundle` + `imp_audio_pc.bundle` (or loose `.wav` fallback) |
| **PC — Epic Games Store** | [MelonLoader](https://melonwiki.xyz/) (IL2CPP, `v0.6.x+`) | `C:\Program Files\Epic Games\VampireSurvivors` | `imp_shaders_pc.bundle` + `imp_audio_pc.bundle` (or loose `.wav` fallback) |
| **Android (ARM64)** | **LemonGX** (recommended with **CLI-Anything**) | `<Android App Data>/MelonLoader/` | `imp_shaders_android.bundle` + `imp_audio_android.bundle` (or loose `.ogg` via reflection-loaded `SoundPool`) |

---

## Key Features

- **Native DLC Pack Categorization**: Registers a synthetic `DlcData` entry (`Injection Mold Protocol`) and custom `ContentGroupType` so imported characters and weapons filter cleanly alongside official DLCs in Character Select, Collection (`Sort by Version`), and `MegaSealPanel` (`Banish DLC`).
- **Customello Character Package Loader**: Automatically discovers and registers `CustomCharacters/<CharacterId>/` folders (`character.json`, `localization.json`, `charsel.png`, `sprites/*.png`) through Vampire Survivors' `RuntimeCharacters.Workshop` pipeline.
- **Data-Driven Native Weapon Engine (`WeaponEngine/`)**: Clean-room C# combat runtime (`ImpWeaponEngine`, 50 ms `ImpSpatialGrid`, zero-GC `ImpObjectPools`, 12-type `ImpStatusEngine`, generic `ImpArchetypeHandlers`, and interactive touch/controller `ImpWeaponSelectorUI` draft modal) driven purely by `WeaponDef.Behavior` in `weapons.json` and generic Unity `.prefab` YAML fields in `imp_weapon_params.json`.
- **12 Data-Driven Weapon Archetypes & 18 Status Effects**: Clean-room implementations of `ExplosiveBolt`, `FlameStream`, `MeleeSweep`, `LaserBeam`, `ThermalBeam`, `SpreadShot`, `ChainLightning`, `OrbitWeapon`, `Boomerang`, `GroundZone`, `DropStrike`, `AreaPulse`, and `AuraField`, plus 18 status effects (DoTs, debuffs, crowd control, and self-buffs) driven by your locally generated `weapons.json` and `status_effects.json`.
- **Keyword Squad System**: Data-driven follower recruitment (`Keywords` extracted locally from your own donor JSONs). Equipping a weapon whose keywords do not match your active champion automatically spawns a compatible, invincible Conga-formation NPC follower (unable to steal pickups) who fires projectiles, auras, ground zones, and weapon rigs from their own position while keeping the weapon in your inventory for HUD, level-ups, and chest evolutions. Includes `PowerPerFollower` / `SquadScaling` champion passives and weapon-level reinforcement followers.
- **Cross-Platform Shaders & Audio**:
  - Dynamically loads platform-specific Unity 6 shader bundles (`imp_shaders_pc.bundle` on PC, `imp_shaders_android.bundle` on Android) via `AssetBundle.LoadAllAssetsAsync`.
  - Cross-platform audio engine supporting Unity `AudioClip` AssetBundles (`imp_audio_pc.bundle` / `imp_audio_android.bundle`), reflection-invoked Android `SoundPool` for loose `.ogg` clips (zero compile-time dependency on `UnityEngine.AndroidJNIModule.dll`), and Windows `winmm.dll` `.wav` fallback.
- **ARM64 & x64 IL2CPP Stability**: Avoids unsafe value-type struct Harmony detours and short ARM64 inline trampolines so the same DLL runs cleanly on both desktop x64 and Android ARM64 `libcoreclr`.

---

## Toolchain & How Each Tool Was Used

This project was researched, reverse-engineered, and built using the following tools:

- **[`rea`](https://github.com/morluto/rea) (Reverse Engineer Anything)**: Orchestrated structured static binary reconnaissance across IL2CPP `libil2cpp.so` / `GameAssembly.dll` symbols, cross-referencing weapon classes, `DlcSystem` methods, and `RuntimeCharacterRegistry` signatures to design clean Harmony hooks without guesswork.
- **[`kuna`](https://github.com/Noelo-Lab/kuna)**: Served as the primary native ARM64/x64 decompiler backend (paired with `rea --provider kuna`) to inspect native IL2CPP method prologues, verify Harmony detour safety thresholds on ARM64, and understand runtime behavior for clean-room reimplementation.
- **[`universal-modder`](https://github.com/rehan-remade/universal-modder) (`um`)**: Used for initial game engine reconnaissance (`um scan`), Unity IL2CPP modding route selection, and verifying loader compatibility and field notes before writing C# runtime patches.
- **[`Customello`](https://github.com/Californ1a/Customello)** *(Vampire Survivors character importer)*: Adopted as the on-disk character package schema (`character.json`, `localization.json`, `charsel.png`, `sprites/*.png`) so extracted characters integrate cleanly with Vampire Survivors' `RegisterWorkshopCharacter` API and remain interoperable with existing character-pack tooling.
- **[`AssetRipper` Premium](https://assetripper.github.io/AssetRipper/)**: Used **locally by the end user** (with `ShaderExportMode: 2`) to export textures, Sprite `.asset` slice rectangles, audio clips, localized character/weapon JSON metadata, and **properly decompiled ShaderLab/HLSL shaders & materials** from the user's own legally owned donor game copy for Unity 6 bundle compilation.
- **`LemonGX` with [`CLI-Anything`](https://github.com/HKUDS/CLI-Anything)**: Used on Android to rapidly patch the Vampire Survivors APK with the IL2CPP MelonLoader runtime (`libcoreclr` + managed `Mods/` and `UserData/` directories) via scripted command-line workflows instead of slow manual GUI repackaging.

---

## Requirements

### On PC (Steam / Xbox for PC / Epic Games)
1. A legal PC copy of **Vampire Survivors** (Steam, Xbox for PC / Microsoft Store, or Epic Games Store).
2. A legal copy of the donor game installed locally.
3. **[MelonLoader](https://melonwiki.xyz/)** (`v0.6.x+`, IL2CPP) installed into your Vampire Survivors directory (launch the game once after installing MelonLoader so `MelonLoader/Il2CppAssemblies/` is generated).
4. **Python 3.10+** with `Pillow` (`pip install pillow`) for running `tools/imp_extract.py`.
5. **AssetRipper**:
   - **AssetRipper Premium (Highly Recommended):** Required for properly decompiled shaders (`ShaderExportMode: 2`) and any other assets that require Premium export.
   - **AssetRipper Free (Supported Fallback):** Okay to use if you do not have Premium — characters, weapons, icons, and audio still work, though custom shaders/VFX may appear glitched or render improperly using built-in 2D fallback materials. (See [Shader Pipeline](#local-asset--shader-extraction-assetripper-premium--free) below.)
6. **Unity 6 (`6000.0.62f1`)** (free Personal edition) with Windows and/or Android Build Support to compile your local shader AssetBundle (optional if using AssetRipper Free).

### On Android
1. A legal Android copy of **Vampire Survivors**.
2. **LemonGX** (recommended with **CLI-Anything** for fast scripted APK patching) applied to Vampire Survivors.
3. A PC (or Unity 6 build environment) to run `tools/imp_extract.py` and (if using AssetRipper Premium) compile `imp_shaders_android.bundle` from your legally owned donor game.

---

## Local Asset & Shader Extraction (AssetRipper Premium / Free)

> **Current Shader Pipeline (Option 2 — AssetRipper Premium Recommended):**  
> **AssetRipper Premium** (`ShaderExportMode: 2`) is **highly recommended** for properly decompiled shaders and any other assets that require Premium export. **AssetRipper Free is okay to use**, as `imp_extract.py` skips `DummyShader` stubs and the mod automatically falls back to Vampire Survivors' built-in URP 2D materials — however, **shaders and VFX may appear glitched, flat, or render improperly** without Premium. **Do not open GitHub issues for shader/VFX glitches if you used AssetRipper Free.**  
> **Roadmap:** Future releases aim to replace this with clean-room open-source shader reimplementations so AssetRipper Premium will no longer be required.

### Step 1: Extract Your Local Pack
Either export your legally owned donor game in AssetRipper Premium (with **Shader Export Mode = Decompile**) and point `imp_extract.py` at the exported folder:

```bash
python3 tools/imp_extract.py \
  --exported-project "/path/to/ExportedProject" \
  --out "./UserData/InjectionMoldProtocol" \
  --stage-shaders "./tools/shader_bundle"
```

Or invoke AssetRipper Premium headlessly directly against your installed donor game directory:

```bash
python3 tools/imp_extract.py \
  --game-dir "/path/to/DonorGame" \
  --assetripper "/path/to/AssetRipper.GUI.Premium.exe" \
  --out "./UserData/InjectionMoldProtocol" \
  --stage-shaders "./tools/shader_bundle"
```

This locally extracts:
- `CustomCharacters/<CharacterId>/` (sprites, portrait `charsel.png`, `character.json`, and `localization.json` containing the character names and descriptions from your own game files)
- `weapons.json` & `imp_weapon_params.json` (weapon stats, `Behavior` routing, Unity `.prefab` YAML serialized fields, and auto-discovered VFX/material bindings)
- `icons/`, `vfx/`, and `audio/`
- Decompiled `.shader`, `.shadergraph`, and `.mat` files staged into `tools/shader_bundle/Assets/imp_bundle/`

### Step 2: Compile Platform Shader Bundles in Unity 6 (`6000.0.62f1`) *(AssetRipper Premium)*
*(If you used **AssetRipper Free**, skip Step 2 and proceed to Step 3 — the mod will fall back to built-in 2D materials.)*

Open `tools/shader_bundle` in Unity `6000.0.62f1` (or run headless batchmode):

```bash
# Build PC (Windows x64) shader bundle -> imp_shaders_pc.bundle
Unity -batchmode -quit -projectPath ./tools/shader_bundle \
  -executeMethod BuildImpShaderBundle.BuildPC

# Build Android (ARM64) shader bundle -> imp_shaders_android.bundle
Unity -batchmode -quit -projectPath ./tools/shader_bundle \
  -executeMethod BuildImpShaderBundle.BuildAndroid
```

Copy the generated `imp_shaders_pc.bundle` (and/or `imp_shaders_android.bundle` + optional `imp_audio_pc.bundle`) into `UserData/InjectionMoldProtocol/`.

### Step 3: Validate Your Local Pack
```bash
python3 tools/validate_pack.py --pack "./UserData/InjectionMoldProtocol"
```

---

## Installation

### PC (Steam / Xbox for PC / Microsoft Store / Epic Games)
1. Install **MelonLoader** onto `VampireSurvivors.exe` and launch once to generate `MelonLoader/Il2CppAssemblies/`.
2. Copy `InjectionMoldProtocol.dll` (from Releases or [building from source](docs/BUILDING.md)) into:
   ```text
   <Vampire Survivors Dir>/Mods/InjectionMoldProtocol.dll
   ```
3. Copy your locally generated asset pack into:
   ```text
   <Vampire Survivors Dir>/UserData/InjectionMoldProtocol/
   ```
   (Ensure `imp_shaders_pc.bundle`, `weapons.json`, `CustomCharacters/`, `icons/`, `vfx/`, and `audio/` are inside that folder.)
4. Launch Vampire Survivors. In Character Select, filter by **Injection Mold Protocol**!

### Android (LemonGX + CLI-Anything)
1. Patch Vampire Survivors using **LemonGX** (via **CLI-Anything** for fast scripted patching) and launch once so the MelonLoader directories initialize.
2. Push `InjectionMoldProtocol.dll` into the game's `Mods/` directory and your locally generated `InjectionMoldProtocol/` folder (containing `imp_shaders_android.bundle`) into `UserData/InjectionMoldProtocol/`.
3. Launch Vampire Survivors and check `MelonLoader/Latest.log` for:
   ```text
   [IMP] === Injection Mold Protocol v3.2.0 Initializing (Android (LemonGX)) ===
   [IMP] Registered synthetic DlcData 'Injection Mold Protocol' (DlcType=8, ContentGroup=12).
   ```

---

## Building from Source

See [`docs/BUILDING.md`](docs/BUILDING.md) for full instructions on building `src/InjectionMoldProtocol.csproj` against Steam, Xbox for PC / Microsoft Store, Epic Games, or extracted Android `Il2CppAssemblies`.

Quick build example (auto-detects Steam, Xbox PC, or Epic):
```bash
dotnet build src/InjectionMoldProtocol.csproj -c Release
```

Or specify a custom game directory:
```bash
dotnet build src/InjectionMoldProtocol.csproj -c Release \
  -p:VampireSurvivorsDir="C:\XboxGames\Vampire Survivors\Content"
```

---

## Architecture & Contributing

- [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) — Deep dive into the synthetic DLC pipeline, Customello loader, cross-platform audio/shader engine, and ARM64/x64 IL2CPP Harmony rules.
- [`docs/BUILDING.md`](docs/BUILDING.md) — Multi-storefront C# compilation and Unity 6 AssetBundle build instructions.
- Pull requests MUST remain strictly clean-room: never commit ripped sprites, audio, shaders, AssetBundles, game binaries, or third-party lore/trademark strings.

---

## License

All original source code and tooling in this repository are licensed under the [MIT License](LICENSE).
