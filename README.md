# Injection Mold Protocol

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Platform: PC + Android](https://img.shields.io/badge/Platform-Windows%20PC%20%7C%20Android-brightgreen.svg)](#supported-platforms)
[![Mod Loader: MelonLoader / LemonLoader](https://img.shields.io/badge/Loader-MelonLoader%20%7C%20LemonLoader-orange.svg)](#requirements)
[![Clean-Room Code Only](https://img.shields.io/badge/Assets-Zero%20Redistributed%20IP-informational.svg)](#legal--ownership-notice)

**Injection Mold Protocol** is a clean-room, cross-platform **Vampire Survivors** DLC-framework mod (built in C# / IL2CPP with [`Harmony`](https://github.com/pardeike/Harmony) and [`Il2CppInterop`](https://github.com/BepInEx/Il2CppInterop)) that registers a synthetic DLC pack category (`Injection Mold Protocol`) across Character Select, Collection (`Sort by Version`), and Banish/Seal menus, loads [`Customello`](https://github.com/Californ1a/Customello)-format character packages, and drives data-driven weapon archetypes, status effects, keyword-matched Squad followers, compiled Unity shaders, and cross-platform audio.

> **Why the name?** I wanted to follow Vampire Survivors' punny DLC naming tradition. *Injection Mold Protocol* nods to plastic-sprue tabletop miniatures while keeping the repository 100% free of third-party trademarks and copyrighted content. Injection Mold... Injection Protocol... get it?

> [!WARNING]
> **Performance Issues & Bugs Disclosure:** This project is experimental, early-stage software. **Expect lots of bugs, rough edges, and noticeable performance issues**—including frame-rate drops during heavy projectile/VFX density, GC/pooling hitches, Android thermal throttling, incomplete weapon or status-effect edge cases, and occasional visual alignment quirks. It is too large to maintain as a one-person project—see [How You Can Help](#how-you-can-help) if you want to pitch in!

---

## Legal & Ownership Notice

- **You MUST legally own both _Vampire Survivors_ and the donor title** whose assets you choose to import locally. The **donor titles** such as _Warhammer Survivors_.
- **Zero copyrighted or trademarked assets are included in this repository.** There are no `.png` sprites, `.ogg`/`.wav` audio clips, `.shader`/`.shadergraph` files, `.bundle` AssetBundles, game `.dll` binaries, or copyrighted character/weapon names or lore descriptions in this repository or its git history.
- All game assets, localized names/descriptions, and shaders are extracted **locally on your own machine** from your own legally purchased installation using the clean-room scripts in [`tools/`](tools/).
- This project is an independent, unofficial community mod and is not affiliated with or endorsed by Poncle Limited or any third-party IP holder.
- Free official Vampire Survivors DLCs, Emerald Diorama and Ante Chamber, are **not** unlocked or modified by this mod. If you're on PC, you'll probably be fine. If you're on Android, you'll have to manually enable them yourself if they do not appear.

---

## Supported Platforms

One compiled assembly (`InjectionMoldProtocol.dll`) runs across **all PC storefronts and Android**:

| Platform / Storefront | Required Mod Loader | Default Game Directory | Audio & Shader Support |
| --- | --- | --- | --- |
| **PC — Steam** | [`MelonLoader`](https://github.com/LavaGang/MelonLoader) (IL2CPP, `v0.6.x+` / `v0.7.4`) | `C:\Program Files (x86)\Steam\steamapps\common\Vampire Survivors` | `imp_shaders_pc.bundle` + `imp_audio_pc.bundle` (or loose `.wav` fallback) |
| **PC — Xbox for PC / Microsoft Store** | [`MelonLoader`](https://github.com/LavaGang/MelonLoader) (IL2CPP, `v0.6.x+` / `v0.7.4`) | `C:\XboxGames\Vampire Survivors\Content` | `imp_shaders_pc.bundle` + `imp_audio_pc.bundle` (or loose `.wav` fallback) |
| **PC — Epic Games Store** | [`MelonLoader`](https://github.com/LavaGang/MelonLoader) (IL2CPP, `v0.6.x+` / `v0.7.4`) | `C:\Program Files\Epic Games\VampireSurvivors` | `imp_shaders_pc.bundle` + `imp_audio_pc.bundle` (or loose `.wav` fallback) |
| **Android (ARM64)** | [`LemonLoader`](https://github.com/LemonLoader/MelonLoader) / [`MelonLoaderInstaller`](https://github.com/LemonLoader/MelonLoaderInstaller) (or `LemonGX` via [`CLI-Anything`](https://github.com/HKUDS/CLI-Anything)) | `<Android App Data>/MelonLoader/` | `imp_shaders_android.bundle` + `imp_audio_android.bundle` (or loose `.ogg` via reflection-loaded `SoundPool`) |

---

## Key Features

- **Native DLC Pack Categorization**: Registers a synthetic `DlcData` entry (`Injection Mold Protocol`) and custom `ContentGroupType` so imported characters and weapons filter cleanly alongside official DLCs in Character Select, Collection (`Sort by Version`), and `MegaSealPanel` (`Banish DLC`).
- **Customello Character Package Loader**: Automatically discovers and registers `CustomCharacters/<CharacterId>/` folders (`character.json`, `localization.json`, `charsel.png`, `sprites/*.png`, `keywords`, `factionKeywords`, and `alwaysHidden`) through Vampire Survivors' `RuntimeCharacters.Workshop` pipeline.
- **Data-Driven Native Weapon Engine (`WeaponEngine/`)**: Clean-room C# combat runtime (`ImpWeaponEngine`, 50 ms `ImpSpatialGrid`, reusable `ImpObjectPools`, 12-type `ImpStatusEngine`, 19 `ImpBehaviorKind` handlers in `ImpArchetypeHandlers`, 100-PPU world-unit radius & normalized sprite scaling, and interactive touch/controller `ImpWeaponSelectorUI` draft modal) driven purely by `weapons.json` and generic Unity `.prefab` YAML fields in `imp_weapon_params.json`.
- **12+ Weapon Archetypes & 18 Status Effects**: Clean-room implementations of `ExplosiveBolt`, `FlameStream`, `MeleeSweep`, `LaserBeam`, `ThermalBeam`, `SpreadShot`, `ChainLightning`, `OrbitWeapon`, `Boomerang`, `GroundZone`, `DropStrike`, `AreaPulse`, `AuraField`, and more, plus status effects (DoTs, debuffs, crowd control, and self-buffs) driven by your locally generated `weapons.json`, `imp_weapon_params.json`, and `status_effects.json`.
- **Faction & Keyword Squad System**: Data-driven follower recruitment (`FactionKeywords` and `Keywords` hydrated from `weapons.json` / `imp_weapon_params.json` and donor character JSONs). Equipping a mismatched weapon reuses an already-active compatible follower or spawns a new invincible Conga-formation NPC follower (`PickupMode.IgnoreAll`) who fires projectiles, auras, ground zones, and weapon rigs from their own position while keeping the weapon in your inventory for HUD, level-ups, and chest evolutions.
- **Cross-Platform Shaders & Audio**:
  - Dynamically loads platform-specific Unity 6 shader bundles (`imp_shaders_pc.bundle` on PC, `imp_shaders_android.bundle` on Android) via `AssetBundle.LoadAllAssetsAsync`.
  - Cross-platform audio engine supporting Unity `AudioClip` AssetBundles (`imp_audio_pc.bundle` / `imp_audio_android.bundle`), reflection-invoked Android `SoundPool` for loose `.ogg` clips (zero compile-time dependency on `UnityEngine.AndroidJNIModule.dll`), and Windows `winmm.dll` `.wav` fallback.
- **ARM64 & x64 IL2CPP Stability**: Avoids unsafe value-type struct Harmony detours and short ARM64 inline trampolines so the same DLL runs cleanly on both desktop x64 and Android ARM64 `libcoreclr`.

<img width="1440" height="3040" alt="Screenshot_20261122-013917_Vampire Survivors" src="https://github.com/user-attachments/assets/28f9bbd2-7b32-432b-afbd-2e2d508fae10" />
<img width="1440" height="3040" alt="Screenshot_20261122-013940_Vampire Survivors" src="https://github.com/user-attachments/assets/82ab9a61-399f-4599-bf4c-9a509e1c2067" />
<img width="1440" height="3040" alt="Screenshot_20261122-013957_Vampire Survivors" src="https://github.com/user-attachments/assets/93629b03-ff72-4a41-bbb2-2ea33e530c0e" />
<img width="1440" height="3040" alt="Screenshot_20261122-014007_Vampire Survivors" src="https://github.com/user-attachments/assets/e926519d-5280-446d-bfa7-1aa0c32b4ac9" />

---

## Roadmap & Scope

### Planned / To Be Included If I Feel Like Getting To It and/or If People Contribute 
- **OST Music**: Local extraction and playback of donor game background music tracks.
- **Possible DLC Characters**: Expanding extractor and runtime support for additional donor DLC characters and their signature kits.
- **Status Effect Improvements**: More faithful damage/stacking/refresh rules, better visual feedback, and reduced per-frame overhead.
- **Squad System Improvements**: Smarter follower formation/animations, cleaner faction/keyword matching and evolution handoffs, and lower overhead.
- **Other Donor Game Elements**: Passives, relic selectors, UI polish, and clean-room HLSL / Shader Graph replacements (`ImpCustomShaderNodes.hlsl`) to eventually eliminate the AssetRipper Premium dependency.
- **Maybe Cut Content or Stuff From the Public Demos**
- **Maybe Custom user-generated content themed around WS**

### Not Planned / Out of Scope
- **Stages / Maps from the Donor Game**: Not planned—WS stages are banal and uninspired cookie-cutter, infinite square maps. The textures and art are cool though.
- **Progression / Unlock System from the Donor Game**: Just go play _Warhammer Survivors_ for that instead.

---

## How You Can Help

**This cannot be built and maintained as a one-person project.** Contributions of all sizes are welcome (as long as PRs remain strictly clean-room with zero copyrighted assets or decompiled donor code):

- **Dynamic Analysis & Performance Profiling**: Use tools like [`Frida`](https://github.com/frida/frida), Cheat Engine, x64dbg, Unity Profiler, Android Perfetto / GPU counters, or custom [`Harmony`](https://github.com/pardeike/Harmony) frame-timing hooks to catch GC allocations, `ImpSpatialGrid` / `ImpObjectPools` bottlenecks, shader stalls, and Android thermal throttling.
- **Learning & Documenting Runtime Game Behavior**: Help trace how **Vampire Survivors** (`Il2CppVampireSurvivors.Runtime`) and donor assemblies behave at runtime (weapon evolution gates, `PickupMode`, `AIType.Conga`, localization hooks, and status interactions).
- **Reverse Engineering & Decompilation**: Use [`rea`](https://github.com/morluto/rea), [`kuna`](https://github.com/Noelo-Lab/kuna), [`universal-modder`](https://github.com/rehan-remade/universal-modder), Ghidra, IDA, angr or Binary Ninja to document clean-room behavioral specs for weapons, passives, and enemy status effects (`kuna` is king).
- **C# / IL2CPP / Unity Shader Coding**: Help optimize hot combat loops, eliminate per-frame allocations, fix edge-case weapon handlers, improve the Squad System & Status Effects, or author clean-room Shader Graph / HLSL replacements. You must use the premium version of AssetRipper for shader decompilation.
- **Contributing Using LLMs & Agentic Tools**: Contributors using coding/RE agents paired with [`rea`](https://github.com/morluto/rea), [`kuna`](https://github.com/Noelo-Lab/kuna), [`universal-modder`](https://github.com/rehan-remade/universal-modder) are welcome as long as they are reviewed prior to pulling a PR—use agents to synthesize clean-room behavior specs, hunt bugs in logs, write validators, and submit reviewed, tested PRs.
- **Filing Detailed Bug Reports**: Test on PC (Steam / Xbox / Epic) or Android and open [Bug Reports](.github/ISSUE_TEMPLATE/bug_report.yml) with exact reproduction steps, frame-time / stutter notes, and `MelonLoader/Latest.log` excerpts *(remember: do not report shader/VFX glitches if using AssetRipper Free without compiled shader bundles)*.
- **Tooling, Testing & CI**: Improve [`tools/imp_extract.py`](tools/imp_extract.py) and [`tools/validate_pack.py`](tools/validate_pack.py), add automated unit tests for keyword/scaling math, or set up GitHub Actions build checks.

---

## Toolchain, Credits & AI Disclosure

### Toolchain (Original Repositories)
- **[`MelonLoader`](https://github.com/LavaGang/MelonLoader)**: Universal Unity mod loader used on PC (alongside **[`Harmony`](https://github.com/pardeike/Harmony)** for runtime method patching and **[`Il2CppInterop`](https://github.com/BepInEx/Il2CppInterop)** for IL2CPP/CoreCLR interop).
- **[`LemonLoader`](https://github.com/LemonLoader/MelonLoader)** & **[`MelonLoaderInstaller`](https://github.com/LemonLoader/MelonLoaderInstaller)** (and local `LemonGX` CLI wrappers built with **[`CLI-Anything`](https://github.com/HKUDS/CLI-Anything)**): Android IL2CPP MelonLoader patching and deployment pipeline. `LemonGX` paired with `CLI-Anything` allows for quicker and easier patching, but you do you.
- **[`rea`](https://github.com/morluto/rea) (Reverse Engineer Anything)**: Orchestrated structured static binary reconnaissance across IL2CPP `libil2cpp.so` / `GameAssembly.dll` symbols, cross-referencing weapon classes, `DlcSystem` methods, and character registries.
- **[`kuna`](https://github.com/Noelo-Lab/kuna)**: Native ARM64/x64 decompiler backend (paired with `rea --provider kuna`) used to inspect IL2CPP method prologues, verify Harmony detour safety thresholds on ARM64, and synthesize clean-room specifications.
- **[`universal-modder`](https://github.com/rehan-remade/universal-modder) (`um`)**: Used for engine reconnaissance (`um scan`), Unity IL2CPP route selection, and pre-release clean-room lint verification (`um publish check`).
- **[`Customello`](https://github.com/Californ1a/Customello)**: Adopted as the on-disk character package schema (`character.json`, `localization.json`, `charsel.png`, `sprites/*.png`) for Vampire Survivors' `RegisterWorkshopCharacter` pipeline. May eventually be deprecated in place of the official Vampire Survivors character importer which is basically the same thing, but whatever.
- **[`AssetRipper`](https://github.com/AssetRipper/AssetRipper)**: Used **locally by the end user** (Premium with `ShaderExportMode: 2` recommended) to export textures, Sprite slices, audio clips, localized character/weapon metadata, prefab YAML, and decompiled ShaderLab/HLSL shaders from their own legally owned donor game copy. You can learn about AssetRipper Premium and purchase it for a small fee here: https://assetripper.com/premium/get/
- **[`Frida`](https://github.com/frida/frida)** *(recommended for contributors)*: Dynamic instrumentation toolkit recommended for live performance profiling and runtime inspection on PC and Android. Pair `Frida` with an LLM for superpowers.

### AI Disclosure
This mod and clean-room extraction toolchain were developed with AI-assisted engineering and reverse-engineering workflows (Antigravity CLI & Gemini models paired with `rea`, `kuna`, and `universal-modder`), with live builds and runtime validation performed against Vampire Survivors `v1.16.111`.

---

## Requirements

### On PC (Steam / Xbox for PC / Epic Games)
1. A legal PC copy of **Vampire Survivors** (`v1.16.111` tested).
2. A legal copy of the donor game installed locally.
3. **[`MelonLoader`](https://github.com/LavaGang/MelonLoader)** (`v0.6.x+` / `v0.7.4`, IL2CPP) installed into your Vampire Survivors directory (launch once so `MelonLoader/Il2CppAssemblies/` is generated).
4. **Python 3.10+** with `Pillow` (`pip install pillow`) for running [`tools/imp_extract.py`](tools/imp_extract.py).
5. **[`AssetRipper`](https://github.com/AssetRipper/AssetRipper)**:
   - **AssetRipper Premium (Highly Recommended):** Required for properly decompiled shaders (`ShaderExportMode: 2`).
   - **AssetRipper Free (Supported Fallback):** Characters, weapons, icons, and audio still work, though custom shaders/VFX may appear glitched or render using built-in 2D fallback materials.
6. **Unity 6 (`6000.0.62f1`)** (free Personal edition) with Windows and/or Android Build Support to compile your local shader AssetBundle (optional if using AssetRipper Free).

### On Android
1. A legal Android copy of **Vampire Survivors** (`v1.16.111` tested).
2. **[`LemonLoader`](https://github.com/LemonLoader/MelonLoader)** / **[`MelonLoaderInstaller`](https://github.com/LemonLoader/MelonLoaderInstaller)** (or `LemonGX` with [`CLI-Anything`](https://github.com/HKUDS/CLI-Anything)) applied to Vampire Survivors. `LemonGX` supports more recent versions of Unity on Android.
3. A PC (or Unity 6 build environment) to run [`tools/imp_extract.py`](tools/imp_extract.py) and (if using AssetRipper Premium) compile `imp_shaders_android.bundle` from your legally owned donor game.

---

## Local Asset & Shader Extraction (AssetRipper Premium / Free)

> **Current Shader Pipeline (AssetRipper Premium Recommended):**  
> **AssetRipper Premium** (`ShaderExportMode: 2`) is **highly recommended** for properly decompiled shaders and any other assets that require Premium export. **AssetRipper Free is okay to use**, as `imp_extract.py` skips `DummyShader` stubs and the mod automatically falls back to Vampire Survivors' built-in URP 2D materials — however, **shaders and VFX may appear glitched, flat, or render improperly** without Premium. **Do not open GitHub issues for shader/VFX glitches if you used AssetRipper Free.**  
> **Roadmap:** Future releases aim to replace this with clean-room open-source shader reimplementations so AssetRipper Premium will no longer be required if I decided to further pursue this project.

### Step 1: Extract Your Local Pack
Either export your legally owned donor game in [`AssetRipper`](https://github.com/AssetRipper/AssetRipper) (with **Shader Export Mode = Decompile**) and point `imp_extract.py` at the exported folder:

```bash
python3 tools/imp_extract.py \
  --exported-project "/path/to/ExportedProject" \
  --out "./UserData/InjectionMoldProtocol" \
  --stage-shaders "./tools/shader_bundle"
```

Or invoke AssetRipper headlessly directly against your installed donor game directory:

```bash
python3 tools/imp_extract.py \
  --game-dir "/path/to/DonorGame" \
  --assetripper "/path/to/AssetRipper.GUI.Premium.exe" \
  --out "./UserData/InjectionMoldProtocol" \
  --stage-shaders "./tools/shader_bundle"
```

This locally extracts:
- `CustomCharacters/<CharacterId>/` (sprites, portrait `charsel.png`, `character.json`, and `localization.json` containing the character names and descriptions from your own game files)
- `weapons.json` & `imp_weapon_params.json` (weapon stats, `Behavior` routing, Unity `.prefab` YAML serialized fields, `Keywords`/`FactionKeywords`, and auto-discovered VFX/material bindings)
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

## Installation (just use AI to do it for you)

### PC (Steam / Xbox for PC / Microsoft Store / Epic Games)
1. Install **[`MelonLoader`](https://github.com/LavaGang/MelonLoader)** onto `VampireSurvivors.exe` and launch once to generate `MelonLoader/Il2CppAssemblies/`.
2. Copy `InjectionMoldProtocol.dll` (from Releases or [building from source](docs/BUILDING.md)) into:
   ```text
   <Vampire Survivors Dir>/Mods/InjectionMoldProtocol.dll
   ```
3. Copy your locally generated asset pack into:
   ```text
   <Vampire Survivors Dir>/UserData/InjectionMoldProtocol/
   ```
   (Ensure `imp_shaders_pc.bundle`, `weapons.json`, `imp_weapon_params.json`, `CustomCharacters/`, `icons/`, `vfx/`, and `audio/` are inside that folder.)
4. Launch Vampire Survivors. In Character Select, filter by **Injection Mold Protocol**!

### Android (LemonLoader / LemonGX)
1. Patch Vampire Survivors using **[`LemonLoader`](https://github.com/LemonLoader/MelonLoader)** / **[`MelonLoaderInstaller`](https://github.com/LemonLoader/MelonLoaderInstaller)** (or `LemonGX` via [`CLI-Anything`](https://github.com/HKUDS/CLI-Anything)) and launch once so the MelonLoader directories initialize.
2. Push `InjectionMoldProtocol.dll` into the game's `Mods/` directory and your locally generated `InjectionMoldProtocol/` folder (containing `imp_shaders_android.bundle`, `weapons.json`, `imp_weapon_params.json`, `CustomCharacters/`, `icons/`, `vfx/`, and `audio/`) into `UserData/InjectionMoldProtocol/`.
3. Launch Vampire Survivors and check `MelonLoader/Latest.log` for:
   ```text
   [IMP] Initializing Injection Mold Protocol v3.2.0 (Android (LemonGX) / Unity 6)...
   [IMP] Registered synthetic DlcData 'Injection Mold Protocol' (DlcType=8, ContentGroup=12).
   ```

---

## Building from Source (again, use AI to do it for you)

See [`docs/BUILDING.md`](docs/BUILDING.md) for full instructions on building [`src/InjectionMoldProtocol.csproj`](src/InjectionMoldProtocol.csproj) against Steam, Xbox for PC / Microsoft Store, Epic Games, or extracted Android `Il2CppAssemblies`.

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

- [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) — Deep dive into the synthetic DLC pipeline, Customello loader, `WeaponEngine/`, cross-platform audio/shader engine, and ARM64/x64 IL2CPP Harmony rules.
- [`docs/BUILDING.md`](docs/BUILDING.md) — Multi-storefront C# compilation and Unity 6 AssetBundle build instructions.
- Pull requests MUST remain strictly clean-room: never commit ripped sprites, audio, shaders, AssetBundles, game binaries, or third-party lore/trademark strings.

---

## License

All original source code and tooling in this repository are licensed under the [MIT License](LICENSE).
