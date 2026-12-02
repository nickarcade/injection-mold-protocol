# Building Injection Mold Protocol from Source

## Prerequisites

- **.NET 6.0+ SDK** (`.NET 8.0 SDK` recommended)
- **Vampire Survivors** with **MelonLoader** (PC) or **LemonGX** (Android) installed and launched at least once so `MelonLoader/Il2CppAssemblies/` and `MelonLoader/net6/` exist.
- **Unity 6 (`6000.0.62f1`)** (optional, required only for building local shader/audio AssetBundles).

---

## 1. Building `InjectionMoldProtocol.dll`

`src/InjectionMoldProtocol.csproj` automatically searches standard Windows installation paths for **Steam**, **Xbox for PC / Microsoft Store**, and **Epic Games Store**, and produces a single cross-platform assembly (`net6.0`) that runs on both PC and Android.

### Auto-Detected PC Build (Steam / Xbox PC / Epic)
```bash
dotnet build src/InjectionMoldProtocol.csproj -c Release
```

### Explicit Storefront Overrides
```bash
# Steam
dotnet build src/InjectionMoldProtocol.csproj -c Release \
  -p:VampireSurvivorsDir="C:\Program Files (x86)\Steam\steamapps\common\Vampire Survivors"

# Xbox for PC / Microsoft Store
dotnet build src/InjectionMoldProtocol.csproj -c Release \
  -p:VampireSurvivorsDir="C:\XboxGames\Vampire Survivors\Content"

# Epic Games Store
dotnet build src/InjectionMoldProtocol.csproj -c Release \
  -p:VampireSurvivorsDir="C:\Program Files\Epic Games\VampireSurvivors"
```

### Headless / CI / Android Extracted Interop Build
If you copied `MelonLoader/Il2CppAssemblies` and `MelonLoader/net6` into a local directory (for example from an Android `LemonGX` install or PC dump):

```bash
dotnet build src/InjectionMoldProtocol.csproj -c Release \
  -p:InteropDir="/path/to/Il2CppAssemblies" \
  -p:MelonLoaderNet6Dir="/path/to/MelonLoader/net6"
```

Output binary:
```text
src/bin/Release/net6.0/InjectionMoldProtocol.dll
```

---

## 2. Building Local Shader, SpriteAtlas & Audio AssetBundles (Unity 6)

After running `tools/imp_extract.py --stage-shaders ./tools/shader_bundle` against your local **AssetRipper** export:

### Automated Helper (`unity` CLI or `Unity -batchmode`)
```bash
# Build PC shader, SpriteAtlas, and audio bundles
bash tools/build_unity_bundles.sh pc

# Build Android shader, SpriteAtlas, and audio bundles
bash tools/build_unity_bundles.sh android
```

### PC (`StandaloneWindows64`)
```bash
Unity -batchmode -quit \
  -projectPath ./tools/shader_bundle \
  -executeMethod BuildImpShaderBundle.BuildPC
```
Outputs `tools/shader_bundle/BuildAssetBundles/PC/imp_shaders_pc.bundle`.

### Android (`ARM64` / Vulkan + GLES3)
```bash
Unity -batchmode -quit \
  -projectPath ./tools/shader_bundle \
  -executeMethod BuildImpShaderBundle.BuildAndroid
```
Outputs `tools/shader_bundle/BuildAssetBundles/Android/imp_shaders_android.bundle`.

### Optional SpriteAtlas Bundles (`imp_sprites_pc.bundle` / `imp_sprites_android.bundle`)
Uses Unity SpriteAtlas V2 (`ImpSpriteAtlasPrebuild.cs`) to pack staged `Assets/imp_bundle/sprites/{icons,vfx}/` PNGs and eliminate runtime PNG/ZLib decode hitches:
```bash
Unity -batchmode -quit -projectPath ./tools/shader_bundle -executeMethod BuildImpShaderBundle.BuildSpritesPC
Unity -batchmode -quit -projectPath ./tools/shader_bundle -executeMethod BuildImpShaderBundle.BuildSpritesAndroid
```

### Optional Optimized Audio Bundles (`imp_audio_pc.bundle` / `imp_audio_android.bundle`)
1. Open `./tools/shader_bundle` in Unity 6 and run **Injection Mold Protocol -> Audit Staged Audio Clips**, then review and run **Injection Mold Protocol -> Optimize Staged Audio Clips (Vorbis SFX Profile)** (`ImpAudioImportOptimizer.cs`, applying `SaveAndReimport()` via `AudioImporter`).
2. Build the audio bundle:
```bash
Unity -batchmode -quit -projectPath ./tools/shader_bundle -executeMethod BuildImpShaderBundle.BuildAudioPC
Unity -batchmode -quit -projectPath ./tools/shader_bundle -executeMethod BuildImpShaderBundle.BuildAudioAndroid
```

### Clean-Room Shader Graph Nodes (`tools/shader_bundle/Assets/Shaders/ImpCustomShaderNodes.hlsl`)
Reflected HLSL custom nodes (`IMP_RadialDissolveMask` and `IMP_ChargeUpGlow` under **Injection Mold Protocol/2D VFX**) provide clean-room Shader Graph building blocks toward removing the AssetRipper Premium dependency.

Copy the resulting `.bundle` file(s) into `UserData/InjectionMoldProtocol/`.
