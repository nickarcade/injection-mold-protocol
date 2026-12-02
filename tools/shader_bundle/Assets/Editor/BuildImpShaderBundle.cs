using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Clean-room multi-platform Unity 6 (6000.0.62f1) AssetBundle builder for Injection Mold Protocol.
/// Compiles user-extracted AssetRipper Premium shaders, materials, and optional audio clips into
/// platform-specific bundles for PC (Steam / Xbox PC / Epic) and Android (LemonGX).
/// </summary>
public static class BuildImpShaderBundle
{
    private const string BundleRoot = "Assets/imp_bundle";
    private const string ShadersDir = BundleRoot + "/shaders";
    private const string MaterialsDir = BundleRoot + "/materials";
    private const string AudioDir = BundleRoot + "/audio";
    private const string SpritesDir = BundleRoot + "/sprites";
    private const string AtlasesDir = BundleRoot + "/atlases";

    [MenuItem("Injection Mold Protocol/Build PC Shader Bundle (Windows64)")]
    public static void BuildPC()
    {
        BuildShadersForTarget(BuildTarget.StandaloneWindows64, "PC", "imp_shaders_pc.bundle");
    }

    [MenuItem("Injection Mold Protocol/Build Android Shader Bundle")]
    public static void BuildAndroid()
    {
        BuildShadersForTarget(BuildTarget.Android, "Android", "imp_shaders_android.bundle");
    }

    [MenuItem("Injection Mold Protocol/Build All Shader Bundles (PC + Android)")]
    public static void BuildAll()
    {
        BuildPC();
        BuildAndroid();
    }

    [MenuItem("Injection Mold Protocol/Build PC SpriteAtlas Bundle (Windows64)")]
    public static void BuildSpritesPC()
    {
        BuildSpritesForTarget(BuildTarget.StandaloneWindows64, "PC", "imp_sprites_pc.bundle");
    }

    [MenuItem("Injection Mold Protocol/Build Android SpriteAtlas Bundle")]
    public static void BuildSpritesAndroid()
    {
        BuildSpritesForTarget(BuildTarget.Android, "Android", "imp_sprites_android.bundle");
    }

    [MenuItem("Injection Mold Protocol/Build PC Audio Bundle (Windows64)")]
    public static void BuildAudioPC()
    {
        BuildAudioForTarget(BuildTarget.StandaloneWindows64, "PC", "imp_audio_pc.bundle");
    }

    [MenuItem("Injection Mold Protocol/Build Android Audio Bundle")]
    public static void BuildAudioAndroid()
    {
        BuildAudioForTarget(BuildTarget.Android, "Android", "imp_audio_android.bundle");
    }

    private static void BuildShadersForTarget(BuildTarget target, string subDir, string bundleName)
    {
        try
        {
            Directory.CreateDirectory(ShadersDir);
            Directory.CreateDirectory(MaterialsDir);
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            var assetPaths = new List<string>();
            CollectAssets(ShadersDir, new[] { ".shader", ".shadergraph" }, assetPaths);
            CollectAssets(MaterialsDir, new[] { ".mat" }, assetPaths);

            if (assetPaths.Count == 0)
            {
                Debug.LogError("[IMP] No decompiled .shader / .shadergraph / .mat files found under Assets/imp_bundle/. Run tools/imp_extract.py with your AssetRipper Premium export first.");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "BuildAssetBundles", subDir));
            Directory.CreateDirectory(outDir);

            var build = new AssetBundleBuild
            {
                assetBundleName = bundleName,
                assetNames = assetPaths.ToArray()
            };

            var manifest = BuildPipeline.BuildAssetBundles(
                outDir,
                new[] { build },
                BuildAssetBundleOptions.ChunkBasedCompression,
                target);

            if (manifest == null)
            {
                Debug.LogError($"[IMP] BuildAssetBundles failed for {target}.");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            Debug.Log($"[IMP] Built {bundleName} ({assetPaths.Count} assets) for {target} at {Path.Combine(outDir, bundleName)}");
        }
        catch (Exception ex)
        {
            Debug.LogError("[IMP] Shader bundle build exception: " + ex);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    private static void BuildSpritesForTarget(BuildTarget target, string subDir, string bundleName)
    {
        try
        {
            Directory.CreateDirectory(SpritesDir);
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            ImpSpriteAtlasPrebuild.GenerateAllAtlases();

            var assetPaths = new List<string>();
            CollectAssets(AtlasesDir, new[] { ".spriteatlasv2" }, assetPaths);
            CollectAssets(SpritesDir, new[] { ".png" }, assetPaths);

            if (assetPaths.Count == 0)
            {
                Debug.LogWarning("[IMP] No sprites or SpriteAtlases staged under Assets/imp_bundle/sprites/.");
                return;
            }

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "BuildAssetBundles", subDir));
            Directory.CreateDirectory(outDir);

            var build = new AssetBundleBuild
            {
                assetBundleName = bundleName,
                assetNames = assetPaths.ToArray()
            };

            var manifest = BuildPipeline.BuildAssetBundles(
                outDir,
                new[] { build },
                BuildAssetBundleOptions.ChunkBasedCompression,
                target);

            if (manifest != null)
            {
                Debug.Log($"[IMP] Built {bundleName} ({assetPaths.Count} sprite/atlas entries) for {target} at {Path.Combine(outDir, bundleName)}");
            }
        }
        catch (Exception ex)
        {
            Debug.LogError("[IMP] Sprite bundle build exception: " + ex);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    private static void BuildAudioForTarget(BuildTarget target, string subDir, string bundleName)
    {
        try
        {
            Directory.CreateDirectory(AudioDir);
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            var assetPaths = new List<string>();
            CollectAssets(AudioDir, new[] { ".ogg", ".wav" }, assetPaths);
            if (assetPaths.Count == 0)
            {
                Debug.LogWarning("[IMP] No audio clips staged under Assets/imp_bundle/audio/.");
                return;
            }

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "BuildAssetBundles", subDir));
            Directory.CreateDirectory(outDir);

            var build = new AssetBundleBuild
            {
                assetBundleName = bundleName,
                assetNames = assetPaths.ToArray()
            };

            var manifest = BuildPipeline.BuildAssetBundles(
                outDir,
                new[] { build },
                BuildAssetBundleOptions.ChunkBasedCompression,
                target);

            if (manifest != null)
            {
                Debug.Log($"[IMP] Built {bundleName} ({assetPaths.Count} audio clips) for {target} at {Path.Combine(outDir, bundleName)}");
            }
        }
        catch (Exception ex)
        {
            Debug.LogError("[IMP] Audio bundle build exception: " + ex);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    private static void CollectAssets(string dir, string[] extensions, List<string> results)
    {
        if (!Directory.Exists(dir)) return;
        foreach (string file in Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories))
        {
            string ext = Path.GetExtension(file);
            foreach (string allowed in extensions)
            {
                if (string.Equals(ext, allowed, StringComparison.OrdinalIgnoreCase))
                {
                    results.Add(file.Replace('\\', '/'));
                    break;
                }
            }
        }
    }
}
