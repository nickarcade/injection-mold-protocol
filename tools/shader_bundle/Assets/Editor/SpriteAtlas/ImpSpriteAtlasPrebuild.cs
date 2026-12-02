// [UNITY-SKILL:SPRITEATLAS]
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

/// <summary>
/// Editor-only SpriteAtlas V2 prebuild generator for Injection Mold Protocol.
/// Packs staged icons and VFX PNGs into Option A (includeInBuild = true) atlases
/// so runtime AssetBundles eliminate main-thread PNG/ZLib decode hitches.
/// </summary>
public class ImpSpriteAtlasPrebuild : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public const string IconsSourceDir = "Assets/imp_bundle/sprites/icons";
    public const string VfxSourceDir = "Assets/imp_bundle/sprites/vfx";
    public const string AtlasesOutDir = "Assets/imp_bundle/atlases";
    public const string IconsAtlasPath = AtlasesOutDir + "/IMP_Icons_Atlas.spriteatlasv2";
    public const string VfxAtlasPath = AtlasesOutDir + "/IMP_VFX_Atlas.spriteatlasv2";

    public void OnPreprocessBuild(BuildReport report)
    {
        GenerateAllAtlases();
    }

    public static List<string> GenerateAllAtlases()
    {
        var generated = new List<string>();

        // Ensure V2 Sprite Packer is active and read back the effective value.
        EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;
        SpritePackerMode activeMode = EditorSettings.spritePackerMode;
        if (activeMode == SpritePackerMode.Disabled)
        {
            Debug.LogError("[IMP-SpriteAtlas] EditorSettings.spritePackerMode remained Disabled; atlases will not pack.");
            return generated;
        }
        Debug.Log($"[IMP-SpriteAtlas] Confirmed EditorSettings.spritePackerMode = {activeMode}.");

        Directory.CreateDirectory(AtlasesOutDir);

        if (GenerateAtlasForFolder(IconsSourceDir, IconsAtlasPath, tightPacking: false, enableRotation: false))
        {
            generated.Add(IconsAtlasPath);
        }
        if (GenerateAtlasForFolder(VfxSourceDir, VfxAtlasPath, tightPacking: true, enableRotation: false))
        {
            generated.Add(VfxAtlasPath);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return generated;
    }

    private static bool GenerateAtlasForFolder(string spriteFolder, string atlasPath, bool tightPacking, bool enableRotation)
    {
        if (!Directory.Exists(spriteFolder))
        {
            return false;
        }

        string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { spriteFolder });
        Object[] sprites = guids
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(IsValidProjectSprite)
            .Select(path => AssetDatabase.LoadAssetAtPath<Sprite>(path))
            .Where(s => s != null)
            .Cast<Object>()
            .ToArray();

        if (sprites.Length == 0)
        {
            Debug.LogWarning($"[IMP-SpriteAtlas] No sprites found under {spriteFolder}.");
            return false;
        }

        // V2 authoring via SpriteAtlasAsset (never construct runtime SpriteAtlas in editor code).
        SpriteAtlasAsset atlasAsset = new SpriteAtlasAsset();
        atlasAsset.Add(sprites);
        SpriteAtlasAsset.Save(atlasAsset, atlasPath);
        AssetDatabase.ImportAsset(atlasPath, ImportAssetOptions.ForceUpdate);

        SpriteAtlasImporter importer = AssetImporter.GetAtPath(atlasPath) as SpriteAtlasImporter;
        if (importer == null)
        {
            Debug.LogError($"[IMP-SpriteAtlas] Failed to load SpriteAtlasImporter for {atlasPath}.");
            return false;
        }

        importer.includeInBuild = true; // Option A: include directly inside AssetBundle / build
        SpriteAtlasPackingSettings packing = importer.packingSettings;
        packing.padding = 2;
        packing.enableTightPacking = tightPacking;
        packing.enableRotation = enableRotation;
        packing.enableAlphaDilation = false;
        importer.packingSettings = packing;

        SpriteAtlasTextureSettings texSettings = importer.textureSettings;
        texSettings.filterMode = FilterMode.Point;
        texSettings.generateMipMaps = false;
        texSettings.sRGB = true;
        importer.textureSettings = texSettings;

        importer.SaveAndReimport();
        Debug.Log($"[IMP-SpriteAtlas] Generated {atlasPath} with {sprites.Length} sprites (tightPacking={tightPacking}, includeInBuild=true).");
        return true;
    }

    private static bool IsValidProjectSprite(string assetPath)
    {
        return !string.IsNullOrEmpty(assetPath) &&
               assetPath.StartsWith("Assets/") &&
               !assetPath.Contains("/Packages/");
    }
}
