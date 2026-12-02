using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor-only audio audit and import-setting optimizer for staged AssetBundle clips.
/// Uses UnityEditor.AudioImporter and SaveAndReimport() (never edits .meta files directly).
/// </summary>
public static class ImpAudioImportOptimizer
{
    private const string AudioDir = "Assets/imp_bundle/audio";
    private const float ShortSfxThresholdSec = 2.0f;

    [MenuItem("Injection Mold Protocol/Audit Staged Audio Clips")]
    public static void AuditAudioAssets()
    {
        string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { AudioDir });
        Debug.Log($"[IMP-Audio] Auditing {guids.Length} clips under {AudioDir} (Read-Only).");

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (clip == null || importer == null) continue;

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            long pcmBytes = (long)clip.samples * Math.Max(1, clip.channels) * 2L;
            string flag = (clip.length >= ShortSfxThresholdSec && settings.loadType == AudioClipLoadType.DecompressOnLoad)
                ? "FLAG:LongClipDecompressOnLoad"
                : "OK";

            Debug.Log(
                $"[IMP-Audio] {Path.GetFileName(path)} | len={clip.length:F2}s ch={clip.channels} " +
                $"freq={clip.frequency}Hz loadType={settings.loadType} fmt={settings.compressionFormat} " +
                $"pcm16={pcmBytes / 1024.0:F1}KB | {flag}"
            );
        }
    }

    [MenuItem("Injection Mold Protocol/Optimize Staged Audio Clips (Vorbis SFX Profile)")]
    public static void OptimizeStagedAudio()
    {
        if (!Directory.Exists(AudioDir))
        {
            Debug.LogWarning($"[IMP-Audio] Directory missing: {AudioDir}");
            return;
        }

        string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { AudioDir });
        int updated = 0;

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (clip == null || importer == null) continue;

            AudioImporterSampleSettings before = importer.defaultSampleSettings;
            bool isShortSfx = clip.length < ShortSfxThresholdSec;
            AudioClipLoadType targetLoad = isShortSfx
                ? AudioClipLoadType.DecompressOnLoad
                : AudioClipLoadType.CompressedInMemory;

            AudioImporterSampleSettings next = before;
            next.loadType = targetLoad;
            next.compressionFormat = AudioCompressionFormat.Vorbis;
            next.quality = 0.7f;
            next.sampleRateSetting = AudioSampleRateSetting.OptimizeSampleRate;

            bool needsReimport =
                before.loadType != next.loadType ||
                before.compressionFormat != next.compressionFormat ||
                Math.Abs(before.quality - next.quality) > 0.01f ||
                importer.loadInBackground == isShortSfx;

            if (!needsReimport) continue;

            importer.loadInBackground = !isShortSfx;
            importer.preloadAudioData = isShortSfx;
            importer.defaultSampleSettings = next;
            importer.SaveAndReimport();

            // Read back applied importer values to verify before/after delta.
            AudioImporter reloaded = AssetImporter.GetAtPath(path) as AudioImporter;
            AudioImporterSampleSettings after = reloaded != null ? reloaded.defaultSampleSettings : next;
            Debug.Log(
                $"[IMP-Audio] Updated {Path.GetFileName(path)}: loadType {before.loadType}->{after.loadType}, " +
                $"fmt {before.compressionFormat}->{after.compressionFormat}, q={after.quality:F2}, loadInBg={!isShortSfx}"
            );
            updated++;
        }

        Debug.Log($"[IMP-Audio] Completed optimization on {updated}/{guids.Length} clips.");
    }
}
